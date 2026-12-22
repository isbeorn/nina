---
title: How a frame flows from camera to disk today
tags:
  - current-state
  - lifecycle
  - pipeline
area: current-state
status: active
contentType: Conceptual
---

# How a frame flows from camera to disk today

A light frame passes through 6 steps: capture, conversion, prepare, save, notification and display. The sequence item starts the next exposure while the previous frame is still processing, and one static lock serializes the prepare step. This page follows one frame through the code on `develop`.

## The path of one light frame

The diagram shows which component starts each step. Dashed arrows are waits.

```mermaid
flowchart TD
    A[TakeExposure.Execute] --> B[ImagingVM.CaptureImage]
    B --> C[Camera driver DownloadExposure]
    C --> D[IExposureData.ToImageData]
    D --> E[ImageControlVM.PrepareImage]
    D --> F[ImageSaveController queue]
    E --> G[Render, debayer, stretch, detect]
    G --> H[ImagePrepared event]
    H --> I[Image panel update and GC.Collect]
    F -.waits for prepare.-> G
    F --> J[SaveToDisk]
    J --> K[ImageSaved event]
    K --> L[Thumbnail, history, plugins]
```

Each step maps to these code locations:

1. **Capture**: `TakeExposure.Execute` awaits `imagingMediator.CaptureImage` (`NINA.Sequencer/SequenceItem/Imaging/TakeExposure.cs:172`). `ImagingVM.CaptureImage` runs on a pool thread under a capture semaphore (`NINA/ViewModel/ImagingVM.cs:205-208`).
2. **Overlap**: the item awaits the previous frame's processing task, starts a new one and returns (`TakeExposure.cs:178-181`). At most one processing task per item exists, and the next exposure runs alongside it.
3. **Conversion**: `ProcessImageData` calls `ToImageData`, starts `PrepareImage` without awaiting it and awaits the image statistics (`TakeExposure.cs:196-201`).
4. **Prepare**: `ImageControlVM.PrepareImage` takes a static semaphore, renders, debayers, stretches and detects stars (`NINA/ViewModel/ImageControlVM.cs:598-692`).
5. **Save**: the single save worker raises `BeforeImageSaved`, awaits the prepare task, raises `BeforeFinalizeImageSaved` and writes the file (`NINA/ViewModel/ImageSaveController.cs:83-103`).
6. **Notification**: the worker raises `ImageSaved` on a separate task (`ImageSaveController.cs:111-126`).

## What the prepare step does

Prepare is one method chain inside the view model that also owns the image panel. It runs these operations in order:

- **Render**: `data.RenderImage()` copies the frame into a 16-bit grayscale `BitmapSource` (`ImageControlVM.cs:607`)
- **Debayer**: for color frames with debayering enabled, through GDI+ and an Accord-based Bayer filter (`ImageControlVM.cs:634`)
- **Stretch**: `ProcessImage` forces a stretch whenever star detection is on (`ImageControlVM.cs:671-679`)
- **Detect**: `DetectStars` runs the selected detector on the stretched image and annotates it (`ImageControlVM.cs:682-688`)
- **Notify**: `ImagePrepared` fires synchronously, inside the lock, with the unstretched image object (`ImageControlVM.cs:649`)
- **Display**: the method assigns `RenderedImage` and `Image` (`ImageControlVM.cs:651-655`)
- **Collect**: `GC.Collect()` runs unconditionally (`ImageControlVM.cs:658`)

The shipped detector takes its candidate image from `renderedImage.Image`, the stretched bitmap (`NINA.Image/ImageAnalysis/StarDetection.cs:69`). It measures each star on the original 16-bit samples.

## Why the save step waits for prepare

Two contracts make the save worker depend on the prepared image. File name patterns include HFR and star count, which `BaseImageData.GetImagePatterns()` reads from the star detection analysis. The `BeforeFinalizeImageSaved` event passes the prepared `IRenderedImage` to plugins before the file is written.

A third use is the `ImageSaved` event, which passes the prepared bitmap as `ImageSavedEventArgs.Image` (`ImageSaveController.cs:118`).

## Who else enters the pipeline

Eight other callers use the same prepare path with different parameters:

| Caller | Location | Stretch and detect |
| --- | --- | --- |
| `TakeSubframeExposure` | `NINA.Sequencer/SequenceItem/Imaging/TakeSubframeExposure.cs:317` | Same as `TakeExposure` |
| Flat items and flat wizard | `AutoBrightnessFlat.cs:346`, `AutoExposureFlat.cs:351`, `SkyFlat.cs:291`, `FlatWizardVM.cs:665` | Stretch on, detect off |
| Autofocus | `NINA.WPF.Base/ViewModel/AutoFocus/AutoFocusVM.cs:391` | Detect off in prepare, detector called separately |
| Plate solving | `NINA.Platesolving/CaptureSolver.cs:55` | Detect off |
| Snapshot | `NINA/ViewModel/Imaging/AnchorableSnapshotVM.cs:396` | Panel defaults |
| Live view | `NINA/ViewModel/ImagingVM.cs:370-373` | Panel defaults, every frame |
| Thumbnail reopen | `NINA/ViewModel/ThumbnailVM.cs:164` | Detect off |
| Plugins | `IImagingMediator.PrepareImage` | Caller's choice |

Each of these shares the static semaphore with the sequence, so a snapshot or a reopened thumbnail delays a light frame's prepare.

## What happens after the file is written

Two built-in subscribers and every subscribed plugin run on the `ImageSaved` task:

- **`ThumbnailVM`**: dispatches to the UI thread and scales the full bitmap to a width of 100 pixels there (`NINA/ViewModel/ThumbnailVM.cs:93-98`)
- **`ImageHistoryVM`**: inserts into `AsyncObservableCollection` instances, which block the calling thread until the UI thread has run the insert (`NINA.Core/Utility/AsyncObservableCollection.cs:44`)

Two sequencer-side consumers use earlier events: `PlatesolvingImageFollower` starts its solve from `BeforeImageSaved` and keeps the frame after the handler returned (`NINA.Sequencer/Trigger/Platesolving/PlatesolvingImageFollower.cs:88-89`), and `SymbolBroker` reads `ImagePrepared` (`NINA.Sequencer/Logic/SymbolBroker.cs:160`). A save that fails raises `ImageSaveFailed` instead (`NINA/ViewModel/ImageSaveController.cs:145`).

The event task has no queue and no limit. If handlers take longer than the frame period, tasks for consecutive frames run concurrently.
