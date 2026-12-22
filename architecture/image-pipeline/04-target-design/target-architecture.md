---
title: How the redesigned image pipeline is layered
tags:
  - target-design
  - architecture
  - layering
area: target-design
status: active
contentType: Conceptual
---

# How the redesigned image pipeline is layered

The target design has four layers: a platform-neutral pixel core, the `NINA.Image` library as the contract and file format layer, a frame pipeline service in the application layer and presentation view models that only display. A frame is analyzed on its array, saved without waiting for the screen and rendered only for a consumer that asks. Version 4 has one contract set: the contracts that need WPF, GDI+ or Accord types are replaced, not kept beside their successors. Decisions D2 to D7 and D20 to D24 in [decision-log](../03-decisions/decision-log.md) fix this shape.

## The four layers and what each one owns

Each layer depends only on the layers below it:

| Layer | Assembly | Owns | Platform |
| --- | --- | --- | --- |
| Pixel core | New public library `NINA.PixelCore` | Statistics, stretch, debayer, NINA v2 detection, edge and line detection, contrast measures, region rendering and preview downscale | `net10.0` |
| Contracts and file formats | `NINA.Image` | Image data and event contracts with pixel core types, file formats, parameter mapping from the profile | Windows today; platform-neutral after milestone H3, see [h3-image-library](../../headless-core/04-milestones/h3-image-library.md) |
| Frame pipeline | `NINA.Application`, opened in V63 | Stage order, concurrency, cancellation, event dispatch | `net10.0-windows` until V41b, then `net10.0` |
| Presentation | `NINA`, `NINA.WPF.Base` | Image panel, thumbnail strip, history, statistics panel, conversion from core buffers to bitmaps | WPF |

The pixel core never references the layers above it. `NINA.Image` calls the core where it calls Accord, GDI+ and WPF today. Conversion to `BitmapSource` belongs to the presentation layer, because only a view needs it.

## How one frame flows in the target design

The diagram shows the stage order for a light frame. Persistence and presentation both start after analysis and do not wait for each other.

```mermaid
flowchart TD
    A[Camera driver] --> B[Frame array and metadata]
    B --> C[Analysis in the pixel core]
    C --> D[ImagePrepared event]
    D --> E[Persistence]
    D --> F[Presentation]
    E --> G[BeforeFinalizeImageSaved, file write]
    G --> H[ImageSaved dispatch per subscriber]
    F --> I[Viewport render off the UI thread]
    I --> J[Image panel and thumbnail]
```

Three properties distinguish this flow from [frame-lifecycle-today](../02-current-state/frame-lifecycle-today.md):

- **Analysis reads the array**: statistics and star detection run on the frame's samples, with no bitmap in between
- **The screen is not on the save path**: the file write waits for analysis and for plugin handlers, never for rendering
- **Rendering is an operation, not a stage**: nothing renders a full-resolution image unless a consumer calls the render operation; the image panel renders what it shows

The flow has no second variant. Version 4 has one built-in detector and one detector contract, and both read frame data (decision D24).

## One contract set in version 4

Decision D21 sets direct replacement. The contracts change on the version 4 line, each in the milestone that builds its successor, and no release contains an old contract next to its successor:

| Part | In version 4 | Milestone |
| --- | --- | --- |
| Detector contract | One frame-based contract under a new name; `IStarDetection` with its rendered-bitmap `Detect` and the `Accord.Point` members are gone | `M2` |
| NINA v1 | Deleted; NINA v2 is the built-in detector | `M2` |
| Stretch and debayer helpers | Pixel core operations; `ColorRemappingGeneral` and `BayerFilter16bpp` are gone | `M3` |
| Prepare and save entry points | Designed for the pipeline service; no prepare task is passed to the save request | `M4` |
| Frame access | Read-only samples with a stated lifetime; pooled buffers held through leases | `M1` for the types, `M4` for their use |
| Panel contract | No full-resolution bitmap member | `M5` |
| Event payloads | Frame, analysis and preview; no bitmap member, no `IRenderedImage` | `M6` |
| Annotator contract | Markers as an overlay of the viewport; drawing on pixels is an optional step with `Magick.NET-Q16` (HD31) | `M5`, `M6` |
| `Accord.Imaging` fork | Deleted from the solution, the packages and the installer | `M7` |

These parts keep their role and their place:

- **The mediators**: `IImagingMediator`, `IImageSaveMediator`, `ICameraMediator`
- **The event set**: `ImagePrepared`, `BeforeImageSaved`, `BeforeFinalizeImageSaved`, `ImageSaved`, `ImageSaveFailed`
- **The detector and annotator plugin model**: one implementation per profile through the selector
- **The image data object**: `IImageData` with samples, metadata and statistics

[plugin-compatibility-rules](plugin-compatibility-rules.md) lists every removed member with its replacement and states the rules that version 4 contracts follow.

## What moves and where to read about it

Each area of change has one design note:

| Area | Change | Note |
| --- | --- | --- |
| Pixel algorithms | From Accord, GDI+ and WPF buffers to spans in the pixel core | [pixel-core](pixel-core.md) |
| Star detection | NINA v2 runs in the core as the only built-in detector; one frame-based contract | [star-detection-in-the-pixel-core](star-detection-in-the-pixel-core.md) |
| Orchestration | From `ImageControlVM` to a pipeline service | [frame-pipeline-orchestration](frame-pipeline-orchestration.md) |
| Saving | Waits for analysis only; the FITS writer works in blocks | [save-path-and-file-formats](save-path-and-file-formats.md) |
| Display | Viewport rendering, thumbnail and history work off the UI thread | [display-and-ui-thread](display-and-ui-thread.md) |
| Events | Per-subscriber dispatch, neutral payloads | [events-and-plugin-fan-out](events-and-plugin-fan-out.md) |
| Memory | Pooled frame buffers with leases, scratch pooling, no forced collection | [memory-and-buffer-ownership](memory-and-buffer-ownership.md) |
| Accord | The imaging fork is deleted; the math packages follow | [accord-removal-stages](accord-removal-stages.md) |
| Contracts | What version 4 removes, what replaces it and the rules from then on | [plugin-compatibility-rules](plugin-compatibility-rules.md) |

## What the design leaves out on purpose

Four topics are outside this redesign:

- **The target framework of `NINA.Image` and `NINA.Core`**: the headless plan in [00-Headless-Index](../../headless-core/00-Headless-Index.md) owns it. This vault removes the WPF, GDI+ and Accord types from the pipeline's contracts; it does not move the assemblies
- **Equipment, profile and sequencer portability**: also owned by the headless plan
- **The migration of user data as a whole and the replacement of `Properties.Settings`**: owned by [user-data-migration](../../headless-core/03-target-design/user-data-migration.md) and [settings-store](../../headless-core/03-target-design/settings-store.md); this vault contributes one step for detector settings
- **Camera driver internals**: drivers keep producing one frame per exposure; the one change is that a driver path rents its frame buffer from the pool, see [memory-and-buffer-ownership](memory-and-buffer-ownership.md)

## How the layers are verified

Each layer has its own kind of proof, scheduled in [roadmap](../05-milestones/roadmap.md):

- **Pixel core**: reference tests with stated tolerances, allocation assertions, benchmarks and an API baseline, all without a UI thread
- **Contracts**: a metadata scan that fails on a WPF, `System.Drawing` or Accord type in a pipeline contract signature, and plugin fixtures in the test project that use each contract
- **Pipeline**: the capture method in [how-the-baseline-was-measured](../01-evidence/how-the-baseline-was-measured.md), repeated after each milestone
- **Presentation**: UI-thread busy time per frame from the same trace
