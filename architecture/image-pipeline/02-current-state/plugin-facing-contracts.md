---
title: Which image pipeline contracts plugins depend on
tags:
  - current-state
  - plugins
  - compatibility
  - contracts
area: current-state
status: active
contentType: Reference
---

# Which image pipeline contracts plugins depend on

Plugins reach the image pipeline through 10 exported service interfaces, 4 events and a set of public classes in `NINA.Image`. Some of these they implement, the rest they consume. In 3.x that difference decides which changes are safe. No automated check pins the public surface today. This page is the inventory that [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md) builds on.

## How plugins obtain pipeline services

The plugin loader exports host services by interface type through the Managed Extensibility Framework (MEF). `PluginLoader` calls `ComposeExportedValue` for each of them (`NINA.Plugin/PluginLoader.cs:583-623`).

These exports belong to the image pipeline:

- **Capture and prepare**: `IImagingMediator`, `ICameraMediator`, `IImageControlVM`, `IImageStatisticsVM`
- **Save and history**: `IImageSaveMediator`, `IImageHistoryVM`
- **Factories**: `IImageDataFactory`, `IExposureDataFactory`
- **Detector selection**: `IPluggableBehaviorSelector<IStarDetection>`, `IPluggableBehaviorSelector<IStarAnnotator>`

## Contracts that plugins implement

Adding a member to any of these interfaces breaks shipped plugins, unless the member has a default implementation:

| Contract | Implemented by | Location |
| --- | --- | --- |
| `IStarDetection` | Detector plugins | `NINA.Image/ImageAnalysis/IStarDetection.cs:27-33` |
| `IStarAnnotator` | Annotator plugins | `NINA.Image/ImageAnalysis/IStarAnnotator.cs:22-24` |
| `IStarDetectionAnalysis` | Returned by a plugin's `CreateAnalysis()` | `NINA.Image/Interfaces/IStarDetectionAnalysis.cs:22` |
| `ICamera` and `IExposureData` | Camera plugins | `NINA.Equipment/Interfaces/ICamera.cs:26-102` |
| `IPluggableBehavior` | Every pluggable part | `NINA.Core/Interfaces/IPluggableBehavior.cs:27-29` |

`IStarDetection.Detect` receives an `IRenderedImage` and a `System.Windows.Media.PixelFormat`. Its parameter and result types expose `Accord.Point`.

## Contracts that plugins consume

Removing or changing a member breaks plugins; adding one is safe. The consumed surface includes:

- **Image objects**: `IImageData`, `IImageArray`, `IRenderedImage`, `IDebayeredImage`, `IImageStatistics`
- **Mediators and view models**: the exports listed above
- **Event argument classes**: `ImageSavedEventArgs`, `BeforeImageSavedEventArgs`, `BeforeFinalizeImageSavedEventArgs`, `ImagePreparedEventArgs`
- **Public concrete classes**: `BaseImageData`, `RenderedImage`, `ImageArray`, `ImageMetaData`, `ImageUtility` with 19 public static methods, `StarDetection`, `ColorRemappingGeneral`, the FITS and XISF classes

Three properties of this surface constrain the design:

- **Raw array exposure**: `IImageArray.FlatArray` returns the frame's `ushort[]` itself, so a plugin can hold or modify it for any length of time
- **Third-party types in signatures**: `Nito.AsyncEx.AsyncLazy` on `IImageData.Statistics`, `OxyPlot.DataPoint` on `IImageStatistics.Histogram`, `BitmapSource` on the rendered-image members
- **Concrete return types**: `IImageDataFactory.CreateBaseImageData` returns `BaseImageData`, not an interface

## Events and the threads that raise them

The 4 frame events and `ImageSaveFailed` differ in thread, ordering and whether they block the pipeline:

| Event | Raised from | Blocks | Handler type |
| --- | --- | --- | --- |
| `IImagingMediator.ImagePrepared` | Pool thread, inside the prepare lock (`NINA/ViewModel/ImageControlVM.cs:649`) | The next prepare | Synchronous |
| `IImageSaveMediator.BeforeImageSaved` | Save worker, before the prepare wait (`NINA/ViewModel/ImageSaveController.cs:83`) | The save | Async, all handlers awaited together |
| `IImageSaveMediator.BeforeFinalizeImageSaved` | Save worker, after prepare (`ImageSaveController.cs:94`) | The save | Async, can add file name patterns |
| `IImageSaveMediator.ImageSaved` | Separate task per frame (`ImageSaveController.cs:111`) | Nothing | Synchronous, no order guarantee across frames |
| `IImageSaveMediator.ImageSaveFailed` | Save worker, after a failed stage (`ImageSaveController.cs:145`) | The next save | Async, all handlers awaited together |

`ImagePrepared` passes the image object from before the stretch, not the processed one (`ImageControlVM.cs:648-649`). Handlers for the async events start in subscription order and run concurrently, so no ordering contract exists between plugins.

## Accord types that installed plugins reference

A metadata scan of 38 installed plugin folders on the development PC found 4 plugins with direct Accord references:

| Plugin | Referenced types |
| --- | --- |
| Hocus Focus | `Accord.Imaging.Filters.Grayscale`, `BaseFilter`, `Accord.Math.Matrix`, `OrdinaryLeastSquares`, `MultipleLinearRegression`, `Accord.Point` |
| Livestack | `Accord.Point`, `Accord.Imaging.Filters.BaseInPlacePartialFilter` |
| Three Point Polar Alignment | `Accord.Point`, `Accord.Math.Geometry.Line`, `Accord.Math.Tools` |
| Advanced API | `Accord.ExtensionMethods` |

The Livestack reference to `BaseInPlacePartialFilter` is inferred to come from calling NINA's public `ColorRemappingGeneral`, which derives from that class.

The scan of all published plugins in [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md) found 15 plugins with direct Accord references, 5 of them into `Accord.Imaging`.

## What protects the surface today

Nothing automated does. The repository has no public API analyzer, no API compatibility check and no public-surface test. Compatibility rests on `CONTRIBUTING.md`, on `AGENTS.md` and on a per-plugin minimum-version table in `NINA.Plugin/PluginCompatibility.cs`.

Version 4 replaces the pipeline part of this surface instead of pinning it. [m0-safety-net-and-baselines](../05-milestones/m0-safety-net-and-baselines.md) adds a generated API difference against 3.x, so every removed or changed member is recorded for plugin authors.
