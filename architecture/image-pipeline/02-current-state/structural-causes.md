---
title: Why the measured hot spots follow from four structural decisions
tags:
  - current-state
  - root-cause
  - architecture
area: current-state
status: active
contentType: Conceptual
---

# Why the measured hot spots follow from four structural decisions

Every hot spot in [where-frame-time-goes](../01-evidence/where-frame-time-goes.md) and [allocation-gc-and-heap-findings](../01-evidence/allocation-gc-and-heap-findings.md) traces back to one of four decisions in the pipeline's structure. Fixing a hot spot in place leaves the decision that produces it. This page names the four decisions, the symptoms each one causes and the evidence for the link.

## Cause 1: persistence waits for display and analysis

The save worker cannot write a file before that frame is stretched and analyzed. The worker awaits the prepare task (`NINA/ViewModel/ImageSaveController.cs:91`), and prepare runs inside the view model that owns the image panel (`NINA/ViewModel/ImageControlVM.cs:594`).

This coupling produces three symptoms:

- **Frame period**: 340 ms to 436 ms of each 470 ms save cycle is a wait for prepare
- **Cross-talk**: a snapshot, a live view frame or a reopened thumbnail takes the same static semaphore and delays a sequence frame
- **No headless path**: a caller that needs only analysis still pays for rendering, and a caller that needs only a file still pays for both

## Cause 2: the working pixel format is a user interface bitmap

Each processing step converts between three representations of the same pixels: the `ushort[]` frame, a WPF `BitmapSource` and a GDI+ `Bitmap`. The frame array is the only representation that analysis needs.

The conversions produce four symptoms:

- **Native copies**: 5 full-frame copies per mono frame, 234 MB for a 52 MB frame
- **Forced collection**: `GC.Collect()` after every frame (`ImageControlVM.cs:658`), added because memory was not reclaimed fast enough after each frame's buffers were released
- **Display dependence**: the shipped detector finds candidates on the stretched 8-bit image, so display settings affect analysis results
- **Contract lock-in**: `IStarDetection.Detect` takes an `IRenderedImage` and a WPF `PixelFormat`, so every plugin detector inherits the bitmap representation

## Cause 3: analysis runs on a general-purpose image library

The in-repo Accord fork implements each filter for arbitrary images and allocates fresh output per call. The detector calls 6 of these filters per frame at scalar speed.

The library choice produces three symptoms:

- **Time**: Canny edge detection and bicubic resize take 331 ms of the 376 ms detection thread time per frame
- **Cache-hostile layout**: Canny stores gradients as `float[width, height]` and scans row by row, so consecutive reads are `height` elements apart (`Accord.Imaging/AForge.Imaging/Filters/Edge Detectors/CannyEdgeDetector.cs:204-230`)
- **Allocation**: the blob label map, the gradient array and per-pixel `PixelData` objects account for 63% of managed allocation, and star detection as a whole for 91%

The fork is also unmaintained upstream. [accord-usage-inventory](accord-usage-inventory.md) lists every call site.

## Cause 4: every consumer restarts from the full-resolution image

No downscaled representation of a frame exists. The image panel, the thumbnail strip and plugin handlers each receive the full bitmap and reduce it themselves, and two of them do so on the UI thread.

Full-resolution fan-out produces four symptoms:

- **Render-time conversion**: 153 ms per frame on the UI thread, because the panel binds the 16-bit bitmap through a `VisualBrush` (`NINA.WPF.Base/View/ImageView.xaml:213-221`)
- **Thumbnail scaling on the UI thread**: 119 ms per frame for a 100-pixel-wide result (`NINA/ViewModel/ThumbnailVM.cs:93-98`)
- **Blocking marshals**: 82 ms per frame during which a pool thread waits for a list insert on the busy UI thread
- **Plugin cost**: Advanced API encodes the 26 MP bitmap twice per frame because the event gives it nothing smaller

## Findings that stand outside the four causes

Four smaller findings need no architectural change, only correct code:

- **FITS writer**: 2 `WriteByte` calls per pixel (`NINA.Image/FileFormat/FITS/FITSData.cs:27-31`)
- **ASCOM conversion**: an unused full-frame `ushort[]` per exposure (`NINA.Image/ImageData/ExposureData.cs:215`)
- **Statistics and stretch tables**: a 256 KB `int[]` and a 128 KB `ushort[]` per call, both on the large object heap (`NINA.Image/ImageData/ImageStatistics.cs:59`, `ImageUtility.GetStretchMap`)
- **Dead x86 mediator**: `ImageSaveMediatorX86` is a leftover from 32-bit releases and is never registered in a `win-x64` build

The 32-bit branch in `Flipped2DExposureData` is an inactive experiment for cameras that deliver more than 16 bits per pixel. It is not a defect, and [pixel-core](../04-target-design/pixel-core.md) treats sample depth as a design requirement.

## How the causes map to the target design

Each cause has one owning note in the target design:

| Cause | Addressed by |
| --- | --- |
| Persistence waits for display and analysis | [frame-pipeline-orchestration](../04-target-design/frame-pipeline-orchestration.md), [save-path-and-file-formats](../04-target-design/save-path-and-file-formats.md) |
| Bitmap as working format | [pixel-core](../04-target-design/pixel-core.md), [memory-and-buffer-ownership](../04-target-design/memory-and-buffer-ownership.md) |
| General-purpose library | [pixel-core](../04-target-design/pixel-core.md), [star-detection-in-the-pixel-core](../04-target-design/star-detection-in-the-pixel-core.md), [accord-removal-stages](../04-target-design/accord-removal-stages.md) |
| Full-resolution fan-out | [display-and-ui-thread](../04-target-design/display-and-ui-thread.md), [events-and-plugin-fan-out](../04-target-design/events-and-plugin-fan-out.md) |
