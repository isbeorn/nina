---
title: "Milestone 7: last Accord.Imaging callers and removal of the fork"
tags:
  - milestones
  - m7
  - accord
area: milestones
status: active
contentType: Reference
---

# Milestone 7: last Accord.Imaging callers and removal of the fork

Milestone 7 moves the last 4 host call sites off the `Accord.Imaging` fork: Bahtinov analysis, contrast detection, sky survey image adjustment and the star annotator. It then deletes the fork project, its package and its installer component. A metadata scan proves that no host assembly references the fork. This completes stage 1 in [accord-removal-stages](../04-target-design/accord-removal-stages.md). Its work items, with the checks that complete each one, are tracked in [m7-work-items](../../work-items/m7/m7-work-items.md).

## Goal and entry criteria

After `M7`, the solution contains no `Accord.Imaging` project and no host assembly references it. Three entry criteria apply:

1. [m1-pixel-core-assembly-and-primitives](m1-pixel-core-assembly-and-primitives.md) is complete; the 4 call sites can move from then on, beside `M2` to `M5`
2. [m2-star-detection-in-the-pixel-core](m2-star-detection-in-the-pixel-core.md) and [m3-array-native-render-stretch-and-debayer](m3-array-native-render-stretch-and-debayer.md) are complete before the fork is deleted, because NINA v1, stretch and debayer are its other callers
3. Roadmap entry V18 (`C5-05`, replacing `Accord`, `Accord.Math` and `Accord.Statistics` per decision CD14 in [code-health-decision-log](../../code-health/02-decisions/code-health-decision-log.md)) is complete before the fork is deleted, because `Accord.Imaging/Accord.Imaging (NETStandard).csproj:36` is currently the sole project referencing `Accord.Statistics` and host callers reach it transitively

## Deliverables

### Edge and line detection in the pixel core

Add an edge detector and a Hough line transform as public core modules. They are new implementations with their own reference tests:

- **Synthetic references**: images with lines at known angles and offsets
- **Tolerance**: stated per module, in degrees and pixels, in the tests of V24 before the port starts

### Bahtinov analysis on the core

Rewrite `BahtinovAnalysis.GrabBahtinov` (`NINA.Image/ImageAnalysis/BahtinovAnalysis.cs:38`) on core modules:

- **Pipeline**: grayscale, edge detection, line detection for the 6 strongest lines, intersection geometry
- **Input**: a frame region instead of a bitmap
- **Result**: line geometry and focus error with core point and line types; the proposed shape replaces the bitmap in `BahtinovImage`
- **Drawing**: the overlay is drawn in the WPF layer from that result

Collect reference inputs first: the repository has no Bahtinov test images. [open-questions](../06-open-items/open-questions.md) lists the need for real mask frames. Record the line angles and the focus error that 3.x gives for each mask frame, and write the tolerance into this note, before the rewrite starts.

### Contrast measures in the core

Rewrite the internals of `ContrastDetection.Measure` (`NINA.Image/ImageAnalysis/ContrastDetection.cs:33`) on core modules:

- **Methods**: every value of `ContrastDetectionMethodEnum`, including the 4 Laplacian-of-Gaussian kernel sizes from 7 to 13 (`ContrastDetection.cs:72-86`)
- **Input**: frame data instead of a rendered image

Contrast values feed the autofocus curve fit. The gate has 2 parts: values within a stated tolerance of the stored references from `M0`, and the same best-focus position on recorded focus runs.

### Sky survey image adjustment

Replace `ImageStatistics`, `BrightnessCorrection` and `ContrastCorrection` in `NINA.WPF.Base/SkySurvey/NASASkySurvey.cs:60-63` with the core's statistics and one lookup table, and update `CacheSkySurveyImageFactory.Render` (`NINA.WPF.Base/SkySurvey/CacheSkySurveyImageFactory.cs:52`) so it does not depend on `ImageUtility.ConvertBitmap` when bitmap helpers leave in `M6`. The result is a display image; gate on a visual comparison and a maximum per-pixel difference for 3 stored survey tiles, written into this note before the change starts.

### Star annotator and shared helpers

Remove the Accord calls from `StarAnnotator` and delete the shared helpers deferred from `M2`:

- **`StarAnnotator`**: remove `Grayscale` (`NINA.Image/ImageAnalysis/StarAnnotator.cs:46`) and `ImageUtility.Convert16BppTo8Bpp` (`StarAnnotator.cs:53`); on-screen star markers render as UI viewport overlays (`M5`), and optional off-screen pixel rasterization uses `Magick.NET-Q16` per revised decision HD31 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md)
- **Shared helpers**: delete `DetectionUtility`, `ImageUtility.Convert16BppTo8Bpp` (`ImageUtility.cs:206`, also called by `ContrastDetection.cs:43` and `BahtinovAnalysis.cs:47,51`) and `FastGaussianBlur(Bitmap)` once `ContrastDetection`, `BahtinovAnalysis` and `StarAnnotator` no longer call them

### Deletion of the fork

Remove the fork once no host code calls it and V18 has replaced host `Accord.Statistics` callers:

- **Solution**: the `Accord.Imaging` project with its 288 files (81,396 lines)
- **Packaging**: the NuGet package `NINA.Accord.Imaging` and the references to it from `NINA.Image` and `NINA.WPF.Base`
- **PostBuild steps**: the `Accord.Imaging.dll` `xcopy` commands in `NINA.Image/NINA.Image.csproj:73` and `NINA.WPF.Base/NINA.WPF.Base.csproj:84`
- **Installer**: the component for `Accord.Imaging.dll` in `NINA.Setup/Product.wxs`
- **Licenses**: `NINA/3rd-party-licenses.txt` and `ThirdPartyLicensesView.xaml` reflect the Accord removal after V18 and `M7`
- **Stray imports**: the `using Accord` directives without a use that [accord-usage-inventory](../02-current-state/accord-usage-inventory.md) lists, including `WaitForTimeSpan.cs:15` and `SymbolController.cs:1`

With V18 complete before `M7` (V25), all 5 Accord assemblies leave before version 4.0, and `M6` (V31) and `H3` (V36) can then delete `IRenderedImage` and make `NINA.Image` headless.

### The metadata scan test

Add the test described in [accord-removal-stages](../04-target-design/accord-removal-stages.md): read the type references of every host assembly and fail on any reference into `Accord.Imaging`. The test has no list of permitted types.

## Exit gates

`M7` is complete when all 5 statements hold:

1. The metadata scan test passes, and the solution and the installer contain no `Accord.Imaging`
2. Contrast detection values are within tolerance on the reference frames for all methods, and best-focus positions match on the recorded focus runs
3. Bahtinov analysis returns line angles and focus error within tolerance on the reference mask frames
4. Adjusted sky survey tiles are within the stated per-pixel difference
5. The removal list records every public member that changed

## What changes for plugins

Three things change for a plugin built for version 4:

- **No imaging fork from the host**: a plugin that needs an `Accord.Imaging` type ships its own copy or replaces the use; the fork is licensed under the LGPL, so an author can keep a copy
- **Analysis inputs**: Bahtinov analysis and contrast detection take frame data
- **Contrast values**: they change within the stated tolerance against 3.x

## Risks specific to this milestone

Two risks need attention:

- **No existing references for Bahtinov or contrast autofocus**: without stored mask frames and focus runs the gates cannot run; collecting them is the first task
- **A changed focus position**: if a new contrast measure moves the best-focus position on any recorded run, the change is a science regression and blocks the milestone
