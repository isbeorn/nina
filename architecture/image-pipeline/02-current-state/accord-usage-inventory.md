---
title: Where NINA uses Accord and what depends on it
tags:
  - current-state
  - accord
  - dependencies
area: current-state
status: active
contentType: Reference
---

# Where NINA uses Accord and what depends on it

Accord appears in the solution in three layers: an in-repo source fork of `Accord.Imaging`, three NuGet packages for math and statistics and the `Accord.Point` type in public star detection contracts. NINA's own code calls about 15 imaging classes. Fifteen published plugins reference Accord types directly ([published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md)). This page lists every use; [accord-removal-stages](../04-target-design/accord-removal-stages.md) describes the way out.

## The three layers

Each layer has a different owner and a different removal cost:

| Layer | Form | Size | Shipped to plugins as |
| --- | --- | --- | --- |
| `Accord.Imaging` | Source fork in `Accord.Imaging/`, `netstandard2.0` | 288 files, 81,396 lines | NuGet package `NINA.Accord.Imaging`, a dependency of `NINA.Image` and `NINA.WPF.Base` |
| `Accord`, `Accord.Math`, `Accord.Statistics` | NuGet 3.8.2-alpha binaries | 3 packages | Dependency of `NINA.Core` (`Accord.Math`) and of the fork (`Accord.Imaging (NETStandard).csproj:36` is the sole project referencing `Accord.Statistics`) |
| `Accord.Point` | Type in `Accord.dll` | 3 public properties | Part of the `IStarDetection` contract types |

The installer ships 5 Accord assemblies (`NINA.Setup/Product.wxs:422-438`). The upstream project is archived.

## Imaging classes that NINA code calls

The host's image processing calls the fork from 6 areas:

| Area | Accord classes | Call sites |
| --- | --- | --- |
| Star detection | `Grayscale`, `ResizeBicubic`, `CannyEdgeDetector`, `SISThreshold`, `BinaryDilation3x3`, `BlobCounter`, `Blob`, `Median`, `Image.Convert16bppTo8bpp`, `SimpleShapeChecker` | `NINA.Image/ImageAnalysis/StarDetection.cs`, `DetectionUtility.cs:55`, `ImageUtility.cs:206` |
| Stretch | `BaseInPlacePartialFilter`, `UnmanagedImage` as base of NINA's `ColorRemappingGeneral` | `NINA.Image/ImageAnalysis/ColorRemappingGeneral.cs` |
| Debayer | Filter base class and `UnmanagedImage` under NINA's `BayerFilter16bpp` | `NINA.Image/ImageAnalysis/BayerFilter16bpp.cs` |
| Contrast detection for autofocus | `Crop`, `Median`, `Convolution`, `ImageStatistics`, `Image.Convert16bppTo8bpp` (via `ImageUtility.Convert16BppTo8Bpp`) | `NINA.Image/ImageAnalysis/ContrastDetection.cs:43,51-114`, `ImageUtility.cs:206` |
| Bahtinov analysis | `Grayscale`, `CannyEdgeDetector`, `HoughLineTransformation`, `HoughLine`, `IntPoint`, `Line`, `Image.Convert16bppTo8bpp` (via `ImageUtility.Convert16BppTo8Bpp`) | `NINA.Image/ImageAnalysis/BahtinovAnalysis.cs:45-199`, `ImageUtility.cs:206` |
| Sky survey images | `ImageStatistics`, `BrightnessCorrection`, `ContrastCorrection` | `NINA.WPF.Base/SkySurvey/NASASkySurvey.cs:60-63` |

The star annotator calls `Grayscale` (`NINA.Image/ImageAnalysis/StarAnnotator.cs:46`) and `ImageUtility.Convert16BppTo8Bpp` (`StarAnnotator.cs:53`, which calls `Accord.Imaging.Image.Convert16bppTo8bpp`). NINA's `NoBlurCannyEdgeDetector` is a public class that derives from the fork's `BaseUsingCopyPartialFilter`.

All of these algorithms are standard image processing: convolution, edge detection, thresholding, morphology, connected-component labeling, bicubic interpolation and the Hough line transform.

## Math and statistics classes outside the image pipeline

The NuGet packages serve numeric code that is independent of image processing:

| Use | Accord classes | Location |
| --- | --- | --- |
| Autofocus curve fits | `PolynomialRegression`, `PolynomialLeastSquares`, `NonlinearLeastSquares`, `LevenbergMarquardt`, `RSquaredLoss`, `SimpleLinearRegression`, `OrdinaryLeastSquares`, `Measures.StandardDeviation` (`GaussianFitting.cs:71`) | `NINA.WPF.Base/Utility/AutoFocus/*.cs` |
| HFR trend trigger | `SimpleLinearRegression`, `OrdinaryLeastSquares` | `NINA.Sequencer/Trigger/Autofocus/AutofocusAfterHFRIncreaseTrigger.cs` |
| Camera regression | `OrdinaryLeastSquares` | `NINA.WPF.Base/ViewModel/Equipment/Camera/CameraVM.cs` |
| Dither offsets | `NormalDistribution` | `NINA.Equipment/Equipment/MyGuider/DitherOffsetSelector.cs` |
| Dome geometry | `Vector3`, `Matrix4x4` | `NINA.Equipment/Equipment/MyDome/DomeSynchronization.cs` |
| Horizon interpolation | `Accord.Math.Tools.Interpolate1D` | `NINA.Core/Model/CustomHorizon.cs` |

Six more files import an Accord namespace without a matched use in this scan: `ImageControlVM.cs`, `AnchorableSnapshotVM.cs`, `PHD2Guider.cs`, `SwitchFilter.cs`, `NINA.Sequencer/SequenceItem/Utility/WaitForTimeSpan.cs:15` (`using Accord.Math`) and `NINA.Sequencer/SymbolController.cs:1` (`using Accord.Math`).

## Accord in public contracts

Three properties in the star detection contract expose `Accord.Point` (`NINA.Image/ImageAnalysis/IStarDetection.cs:44-65`):

- **`StarDetectionParams.MatchStarPositions`**: `List<Accord.Point>`
- **`DetectedStar.Position`**: `Accord.Point`
- **`StarDetectionResult.BrightestStarPositions`**: `List<Accord.Point>`

Three public NINA classes derive from fork base classes and are therefore part of the same surface: `ColorRemappingGeneral`, `BayerFilter16bpp` and `NoBlurCannyEdgeDetector`.

## What plugins bind to

Fifteen of 127 published plugins targeting 3.x reference Accord assemblies ([published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md)); 4 of 38 locally installed plugin folders on the development PC also did, see [plugin-facing-contracts](plugin-facing-contracts.md). Two consequences follow for 3.x:

- **The assemblies have to ship**: removing an Accord DLL from the 3.x installer breaks Hocus Focus, Livestack and Three Point Polar Alignment at load time
- **The derived classes have to keep their base**: a plugin that calls `ColorRemappingGeneral` binds to its Accord base class

Neither consequence applies to version 4, where every plugin is rebuilt, see [accord-removal-stages](../04-target-design/accord-removal-stages.md).

## Tests that pin current behavior

Existing tests cover measurement math and utility behavior, not end-to-end detection on real frames. `NINA.Test/Image/StarDetectionMeasurementTest.cs` has 4 tests on synthetic stars. `NINA.Test/Image/ImageAnalysis/ImageAnalysisUtilityBehaviorTest.cs` has 13 tests on helpers such as `ResizeForDetection` and `NoBlurCannyEdgeDetector`.

The 84 v1 fingerprints on the v2 branch are the first end-to-end pin, see [prior-star-detection-work](../01-evidence/prior-star-detection-work.md).
