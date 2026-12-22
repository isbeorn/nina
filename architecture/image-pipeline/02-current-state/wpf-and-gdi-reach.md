---
title: How far WPF and GDI+ reach into the image libraries
tags:
  - current-state
  - wpf
  - cross-platform
  - dependencies
area: current-state
status: active
contentType: Reference
---

# How far WPF and GDI+ reach into the image libraries

Every library that `NINA.Image` depends on targets Windows Presentation Foundation (WPF), so the image library cannot become platform-neutral by itself. The pixel-level code inside it needs 2 enums, a stopwatch helper, a progress type and 4 log calls from those libraries. That gap between the project dependency and the real dependency is what makes a separate pixel core practical.

## Target frameworks and WPF use per project

All 8 libraries in the image pipeline's dependency chain target `net10.0-windows` with `UseWPF` enabled:

| Project | C# files | Files importing `System.Windows` | Files importing `System.Drawing` | References |
| --- | ---: | ---: | ---: | --- |
| `NINA.Core` | 262 | 127 | 0 | None |
| `NINA.Profile` | 71 | 4 | 0 | Core |
| `NINA.Astrometry` | 57 | 15 | 1 | Core, Profile |
| `NINA.Image` | 68 | 17 | 10 | Accord.Imaging, Astrometry, Core, Profile |
| `NINA.Equipment` | 309 | 15 | 7 | Image and below |
| `NINA.PlateSolving` | 27 | 3 | 1 | Equipment, Image and below |
| `NINA.Sequencer` | 304 | 107 | 2 | WPF.Base and below |
| `NINA.WPF.Base` | 150 | 73 | 3 | Accord.Imaging, Image and below |

`NINA.Image` also enables Windows Forms.

## What NINA.Image takes from WPF and GDI+

Inside `NINA.Image`, 17 files import `System.Windows` (including `System.Windows.Media.Imaging`) and 10 import `System.Drawing`. The uses fall into 4 groups:

- **Public contracts**: `BitmapSource` on `IRenderedImage`, `IImageData.RenderBitmapSource()` and `IStarAnnotator`; `PixelFormat` on `IStarDetection.Detect`
- **Working format**: `BitmapSource` and `System.Drawing.Bitmap` as intermediate pixel buffers in `ImageUtility` and the detectors
- **Encoding and decoding**: `BaseImageData.SaveTiff` (`NINA.Image/ImageData/BaseImageData.cs:427-468`) calls `RenderBitmapSource()` at line 465 and writes through WPF `TiffBitmapEncoder`; `BaseImageData.FromFile` (`BaseImageData.cs:573-589`) decodes GIF (`GifBitmapDecoder`), TIFF, JPEG and PNG through WPF bitmap decoders
- **Dispatcher**: `RenderedImage.GetThumbnail` marshals to the UI thread (`NINA.Image/ImageData/RenderedImage.cs:115-127`)

Only the first group is fixed by plugin compatibility. The working-format use is an implementation choice.

## What the pixel code takes from the NINA libraries

The analysis code under `NINA.Image/ImageAnalysis` uses 5 things from `NINA.Core`:

| Item | Occurrences | Replaceable by |
| --- | ---: | --- |
| `SensorType` enum | 46 | A layout enum owned by the pixel core |
| `MyStopWatch` | 18 | Timings returned in a diagnostics value |
| `NoiseReductionEnum` | 17 | A parameter enum owned by the pixel core |
| `ApplicationStatus` progress | 11 | `IProgress<T>` over a core-owned type |
| `Logger` calls | 4 | Diagnostics returned to the caller |

It takes nothing from `NINA.Profile` or `NINA.Astrometry`, apart from one image-scale calculation in the v1 detector (`NINA.Image/ImageAnalysis/StarDetection.cs:79`).

## Where the dependency on NINA libraries is real

File formats and metadata are the parts of `NINA.Image` that need the NINA libraries. FITS and XISF writers read `ImageMetaData`, which references coordinate types from `NINA.Astrometry` and settings interfaces from `NINA.Profile`.

Two native bindings also live in `NINA.Image`: 43 P/Invoke declarations for CFITSIO and 7 for LibRaw. The declarations are platform-neutral; the bundled binaries are Windows x64.

## Related work on other branches

The repository has an `experiments/avalonia` branch, 1 commit ahead of `develop`, that adds `NINA.Avalonia`, `NINA.Avalonia.Controls` and `NINA.Sequencer.Avalonia` projects. This vault did not analyze it. The branch is related exploration; the reason to keep the pixel core free of WPF is the owner's goal of a foundation for a possible cross-platform library, recorded as D4 in [decision-log](../03-decisions/decision-log.md).
