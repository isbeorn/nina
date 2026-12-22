---
title: How the frame pipeline orders analysis, saving and display
tags:
  - target-design
  - pipeline
  - concurrency
area: target-design
status: active
contentType: Conceptual
---

# How the frame pipeline orders analysis, saving and display

A frame pipeline service takes over the work that `ImageControlVM.PrepareImage` does today. It runs analysis once per frame, then starts persistence and presentation independently. Its entry points are designed for that job in version 4; the ones that grew around `ImageControlVM` are replaced. This note is the design for cause 1 in [structural-causes](../02-current-state/structural-causes.md).

## Stages and what each one produces

The service runs 4 stages per frame. Each stage has one output that later stages read:

| Stage | Work | Output | Runs on |
| --- | --- | --- | --- |
| Analysis | Statistics, star detection, debayer when a consumer needs color planes, the preview buffer for event payloads | Analysis result on the image data object, preview buffer | Pool threads, one frame at a time |
| Notification | `ImagePrepared` | Nothing | The analysis thread, in frame order |
| Persistence | `BeforeFinalizeImageSaved`, file write, `ImageSaved` dispatch | File | The save worker |
| Presentation | Viewport render, annotation, panel and thumbnail update | Frozen bitmap of what the panel shows | Pool thread, then one UI post |

Analysis is the only stage that every frame must complete before another stage starts. No stage renders the frame at full resolution.

## Ordering guarantees the service keeps

Built-in consumers and plugins rely on the order of events. The service guarantees 5 orderings:

- **Analysis before `ImagePrepared`**: the analysis result is complete when handlers run
- **`ImagePrepared` in frame order**: one handler invocation at a time
- **`BeforeFinalizeImageSaved` after analysis**: handlers read HFR and star count for file name patterns
- **`ImageSaved` after the file exists**: as in 3.x
- **`ImageSaved` in frame order per subscriber**: new in version 4, see [events-and-plugin-fan-out](events-and-plugin-fan-out.md)

## What preparing a frame means

In 3.x, `IImagingMediator.PrepareImage` returns `Task<IRenderedImage>`, and the task completes after render, stretch, detection, the panel update and a forced collection.

In version 4, preparing a frame means analysis plus notification. The entry point returns the analyzed frame when both are complete (decision D26 in [decision-log](../03-decisions/decision-log.md)). Two consequences follow:

- **The save worker waits less**: it waits for analysis and never for rendering
- **The panel update is not part of the task**: a caller that awaits the task cannot assume the screen already shows the frame

The recorded facts in [decision-log](../03-decisions/decision-log.md) show that no in-repo code reads panel state after the prepare task.

## Entry points in version 4

The service is reached through the mediators. Decision D26 sets the shapes of prepare and of the save request; member names, parameters and the other rows are settled in [m4-frame-pipeline-and-save-decoupling](../05-milestones/m4-frame-pipeline-and-save-decoupling.md):

| 3.x entry point | Version 4 |
| --- | --- |
| `IImagingMediator.PrepareImage(IImageData, ...)` returning `Task<IRenderedImage>` | Prepare returns the analyzed frame |
| `IImagingMediator.CaptureAndPrepareImage` | Capture, then the same |
| `IImageControlVM.PrepareImage` | Removed; a view model is not a processing entry point |
| `IImageSaveMediator.Enqueue(imageData, prepareTask, ...)` | A save request with the frame, its capture token or intent and save options; no prepare task |
| `IImagingMediator.StartLiveView` | Display-only requests, coalesced |
| `PrepareImageParameters` | Reviewed; detect, stretch and capture intent flags select analysis, priority and presentation work |

The prepare task as a parameter of the save request is the pattern that tied saving to the screen. To correlate `PrepareImage` and `Enqueue` without colliding when a simulator or cache reuses one `IImageData` reference, each capture carries a per-capture token or request ID and an explicit `CaptureIntent` (for example `SequenceSave` versus `DisplayOnly`) passed at prepare time. The service keys analysis completion on that token instead of on `IImageData` object identity, and uses `CaptureIntent` to prioritize sequence-save frames before display-only requests.

## Concurrency rules

The service replaces the static semaphore in `ImageControlVM` (`NINA/ViewModel/ImageControlVM.cs:598`) with explicit rules:

- **One analysis at a time**: bounds scratch memory and keeps `ImagePrepared` ordered
- **Sequence frames first**: a frame that is queued for saving runs before display-only requests
- **Display-only requests coalesce**: of several pending live view frames, snapshots without save or reopened thumbnails, only the newest one is analyzed and shown
- **Presentation shows the latest frame**: if a newer frame finishes analysis before an older one is drawn, the older render is dropped
- **Nothing is dropped from saving**: coalescing never applies to a frame in the save queue

The number of frames in memory stays bounded: 1 in capture, 1 in analysis and up to `SaveQueueSize` in the save queue, plus the frame on the panel, queued `ImageSaved` events and leases that plugins hold, see [memory-and-buffer-ownership](memory-and-buffer-ownership.md).

## Leases along the pipeline

Frame buffers come from a pool, and every stage that keeps a frame holds a lease on it (decision D25). The service is the place where those leases begin and end:

- **Start**: the driver path rents the buffer, and the service takes over the frame's first lease
- **Stages**: the save queue entry, each queued `ImageSaved` event and the image panel take their own lease
- **Handlers**: a handler reads the frame's samples while it runs; a handler that keeps them takes a lease or copies
- **End**: the service releases its lease after the frame's last stage; the buffer returns to the pool when every other holder has released too

A frame that the service drops through coalescing is released at once. [memory-and-buffer-ownership](memory-and-buffer-ownership.md) defines the pool, the leases and what a mistake leads to.

## Diagnostics the service records per frame

Each frame produces one debug-level log record with its stage timings: analysis, notification handlers, wait before save, file write and presentation. The pixel core returns its own timings and scratch volume in the analysis result.

These records answer the question this project started with, per method and per frame, without an external profiler. They also supply the numbers for the milestone gates in [roadmap](../05-milestones/roadmap.md).

## Where the service lives

The pipeline service lives in the headless `NINA.Application` layer, which `ImageSaveController` in the executable calls, and the registration method of `NINA.Application` (V63), which `NINA.Composition` takes over in H7 (decision HD17 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md)), registers both the service and the shared `IFramePool` instance via dependency injection. Placing the `IFramePool` contract in `NINA.PixelCore` lets `NINA.Equipment` and core driver plugins inject and rent from the same pool without referencing a UI shell.

`ImageControlVM` keeps its role as the view model of the image panel and loses its role as the processing engine. Because the pipeline service holds no WPF types, both the WPF shell and any headless host resolve the same service through the mediators.
