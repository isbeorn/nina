---
title: "Milestone 4: frame pipeline and save decoupling"
tags:
  - milestones
  - m4
  - pipeline
  - save
area: milestones
status: active
contentType: Reference
---

# Milestone 4: frame pipeline and save decoupling

Milestone 4 moves orchestration out of `ImageControlVM` into a pipeline service with designed entry points. Preparing a frame completes after analysis, so the save worker no longer waits for rendering or for the image panel. Frame buffers come from the pool and are held through leases from here on. The FITS writer converts samples in blocks. Each frame logs its stage timings. Its work items, with the checks that complete each one, are tracked in [m4-work-items](../../work-items/m4/m4-work-items.md).

## Goal and entry criteria

After `M4`, the time between two saved frames is bounded by capture, analysis and file write, not by the screen. Two entry criteria apply: [m3-array-native-render-stretch-and-debayer](m3-array-native-render-stretch-and-debayer.md) is complete, and the project `NINA.Application` exists (V63).

## Deliverables

### The pipeline service

Add the service described in [frame-pipeline-orchestration](../04-target-design/frame-pipeline-orchestration.md) to the headless `NINA.Application` layer, registered alongside `IFramePool` in the registration method of `NINA.Application` (V63), which `NINA/Utility/IoCBindings.cs` calls and `NINA.Composition` takes over in H7 (decision HD17 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md)):

- **Stages**: analysis, notification, persistence hand-off and presentation hand-off
- **Concurrency**: one analysis at a time, sequence frames before display-only requests, coalescing for display-only requests
- **Removal**: the static semaphore in `ImageControlVM` and the processing code in `ProcessAndUpdateImage`

`ImageControlVM` keeps its role as the panel's view model and loses its role as the processing engine.

### Entry points designed for the service

Replace the entry points that grew around `ImageControlVM` with ones that state what the service does. Decision D26 in [decision-log](../03-decisions/decision-log.md) sets the shapes of prepare and the save request; member names and parameters are settled in this milestone:

- **Prepare**: takes the frame plus a per-capture token or request ID and an explicit `CaptureIntent` (for example `SequenceSave` versus `DisplayOnly`), and returns the analyzed frame when analysis and notification are complete; the panel update is not part of the task
- **Save request**: takes the frame, its capture token and its save options; the caller no longer passes a prepare task, and keying completion by token avoids `IImageData` reference collisions when a simulator or cache reuses one instance
- **Parameters**: `PrepareImageParameters` is reviewed; its detect, stretch and capture intent flags select analysis, priority and presentation work
- **Old members**: `IImagingMediator.PrepareImage` and `IImagingMediator.CaptureAndPrepareImage` with their `Task<IRenderedImage>` results, `IImagingVM.PrepareImage`, `IImagingVM.CaptureAndPrepareImage`, `IImageControlVM.PrepareImage` and the prepare-task parameter of `IImageSaveMediator.Enqueue` are removed in the same change

In-repo callers move to the new entry points: autofocus, plate solving, flats, the snapshot panel and the thumbnail reopen path, listed in [frame-lifecycle-today](../02-current-state/frame-lifecycle-today.md).

### Pooled frame buffers and leases

Put the pool and lease types from `M1` to use (decision D25), as designed in [memory-and-buffer-ownership](../04-target-design/memory-and-buffer-ownership.md):

- **DI-injected pool**: the `IFramePool` contract lives in `NINA.PixelCore`, and composition registers one shared pool instance so the pipeline service, `NINA.Equipment` and core driver plugins inject the same pool; free buffers kept, idle period and trim on camera disconnect are set here from a capture
- **Two-phase rent and host holders**: driver and decoder paths rent an `IWritableFrameLease<T>`, dispose it on failure or call `Freeze()` into an `IFrameLease<T>` on success; the service, the save queue entry and the panel each hold their own lease, and coalescing releases a dropped frame at once
- **Frame access contract**: the image data object hands out read-only samples under the lifetime rule and a generation-guarded `Lease(holder)` call; `IImageArray.FlatArray` and `IImageArray.FlatArrayInt` (`NINA.Image/Interfaces/IImageArray.cs:19`) no longer hand out raw arrays
- **Handler scope**: each delivery hands the subscriber its own scoped view wrapper that ends when the handler finishes
- **Driver paths**: the exposure data path, the ASCOM conversion and the simulator's random and directory modes rent their buffer; each native camera family that allocates its array on the NINA side follows after a check on real hardware, and a family that is not converted runs with unpooled leases
- **Diagnostics and warning**: `IFramePool.LeaseLeaked` logs collected unreturned leases with their holder label, and a holder with more than a set number of live leases is logged and shown as a notification; the number is set here

### Presentation hand-off

The service hands the analyzed frame to the panel after notification. In `M4` the panel still shows the full bitmap; a presentation adapter in `NINA.WPF.Base` creates it on a pool thread, because `NINA.Application` has no WPF type, and the panel assigns it with one dispatcher post. `M5` replaces the full bitmap with the viewport.

### Block-wise FITS writer

Replace the per-byte loop in `FITSData.Write` and the padding loops with the block conversion in [save-path-and-file-formats](../04-target-design/save-path-and-file-formats.md). Keep the old writer in the test project as the reference for hash comparison.

### Per-frame diagnostics

Log one debug-level record per frame with the stage timings from the service and the core's diagnostics value. Document the record format next to the capture tools.

## Exit gates

`M4` is complete when all 9 statements hold:

1. Files from the new FITS writer have the same SHA-256 hashes as files from the old writer on the reference set
2. An event-order test passes: analysis result complete in `ImagePrepared`, in `BeforeFinalizeImageSaved` and in `ImageSaved`, and `ImagePrepared` raised in frame order
3. A test with an artificially slow presentation stage shows unchanged save completion times
4. A test confirms that no frame queued for saving is dropped or reordered under coalescing
5. The frame period at 0.1s exposures is below the threshold set in `M0`
6. The removal list records every removed entry point, `IImageArray.FlatArray` and `IImageArray.FlatArrayInt` with their replacements
7. A capture with the simulator in random mode shows no frame-sized allocation per exposure after warm-up
8. A leak test passes: after 300 frames and a disconnect, every buffer was released or is held by a named holder, and the pool keeps no more than its bound
9. A misuse test passes: a fixture that reads a frame after its handler returned gets an exception, and a fixture that holds leases past the warning number is named in the log

## What changes for plugins

Three things change for a plugin that captures or saves images:

- **Entry points**: prepare and save requests have new signatures; the removal list in [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md) names each old member and its replacement
- **Timing**: prepare completes before the panel shows the frame; no contract promised panel state, and the recorded facts in [decision-log](../03-decisions/decision-log.md) show that no in-repo code reads it
- **Frame lifetime**: samples are readable during a handler or an awaited call; a plugin that keeps a frame takes a lease or copies

Verify a sequence with a file pattern that contains `$$HFR$$` and `$$STARCOUNT$$`, and confirm the values in the file names.

## Risks specific to this milestone

Five risks need attention:

- **Host code that keeps a frame without a lease**: any in-repo holder that the table in [memory-and-buffer-ownership](../04-target-design/memory-and-buffer-ownership.md) does not name; the scoped views turn such a read into an exception, and the leak test names the holder
- **A vendor SDK that writes into a pooled buffer differently**: buffer size, pinning and alignment are checked per family on real hardware before that family rents
- **Hidden ordering dependencies**: code that relied on the panel update happening before `ImagePrepared` or before the save; the event-order test covers the documented cases only
- **Live view regressions**: coalescing changes which frames are shown; compare displayed frame rate before and after
- **Entry points designed without their users**: plugins that capture and save their own frames are the users; the preview packages let their authors build against the shapes before version 4.0, and no port is required (decision D29)
