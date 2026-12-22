---
title: What the star detection v2 branch already delivers
tags:
  - evidence
  - star-detection
  - prior-work
area: evidence
status: active
contentType: Reference
---

# What the star detection v2 branch already delivers

The branch `experiments/star-detection-v2` contains a reviewed audit of the shipped detector, a second detector that reads linear data, an optional plugin contract for it and a benchmark suite with 84 stored v1 results. This design reuses all four instead of inventing replacements. This page summarizes the branch; the branch documents remain the source of truth.

## Branch facts

The branch is 1 commit (`a61f5763f`, "Star detection v2") on top of the `develop` commit from 2026-09-03. It changes 67 files and adds 9,026 lines. `develop` has moved since, so the branch needs a rebase before any of it merges.

Five documents on the branch describe the work:

- **`NINA.Image/STAR_DETECTION_REVIEW.md`**: audit of the shipped detector, dated 2026-09-08
- **`NINA.Image/RAW_STAR_DETECTION_DESIGN.md`**: design of the linear-data detector
- **`NINA.Image/RAW_STAR_DETECTION_IMPLEMENTATION.md`**: implementation and validation checklist
- **`NINA.Benchmark/STAR_DETECTION.md`**: benchmark commands and metric definitions
- **`NINA.Benchmark/STAR_DETECTION_RESULTS.md`**: local validation results

## The audit of the shipped detector (NINA v1)

The audit confirms the cost profile in [where-frame-time-goes](where-frame-time-goes.md) and lists 8 weaknesses. On an AMD Ryzen 9 7950X, v1 at Normal sensitivity takes a median of 243 ms and allocates 91.8 MiB per detection on 6252 x 4176 frames. Preparation, which is conversion, resize and edge detection, accounts for 71% of detector time at Normal.

The weaknesses are one reason why decisions D6 and D24 in [decision-log](../03-decisions/decision-log.md) remove v1 from version 4 instead of porting it:

- **Display dependence**: candidate discovery reads the stretched image, so stretch settings change which stars v1 finds
- **Color autofocus**: the autofocus path can measure the raw Bayer mosaic instead of luminance
- **Width boundary**: noise reduction changes behavior at an image width of 1552 pixels
- **Orientation-dependent rejection**: elongated stars pass or fail depending on their angle
- **Sensitivity scale policy**: High is not consistently more sensitive than Normal
- **Positive-only flux**: HFR grows with aperture size under noise
- **No validity flags**: saturated and blended stars return ordinary numbers
- **Unbounded star matching**: autofocus can change its star population between exposures

## The linear-data detector (NINA v2)

NINA v2 is implemented on the branch and selectable per profile, with v1 as the default. Its code lives in `NINA.Image/ImageAnalysis/Raw` (8 files) plus the adapter `RawStarDetection.cs`.

Four properties make it fit the target design in [star-detection-in-the-pixel-core](../04-target-design/star-detection-in-the-pixel-core.md):

- **No bitmap input**: it reads `IImageData.Data.FlatArray` directly and needs no stretch, no `BitmapSource` and no Accord type
- **CFA aware**: it samples color mosaics through a 3 x 3 linear interpolation without allocating RGB planes
- **Bounded resources**: 1 worker per megapixel up to 8, pooled scratch buffers released in `finally` blocks, cancellation checked inside tiles
- **Runs before preview**: the branch changes `ImageControlVM.PrepareImage` so raw analysis completes before rendering starts

Its only dependencies outside the base class library are `System.Drawing.Rectangle`, 2 enums from `NINA.Core` and the `IImageData` and `StarDetectionParams` contract types.

## The optional contract for raw-capable detectors

The branch adds an optional interface for frame-based detection, without changing `IStarDetection`:

```csharp
public interface IRawStarDetection : IStarDetection {
    string MeasurementVersion { get; }

    Task<StarDetectionResult> DetectRaw(
        IImageData image,
        SensorType sensorLayout,
        StarDetectionParams parameters,
        IProgress<ApplicationStatus> progress,
        CancellationToken token);
}
```

A detector that implements it receives the frame and the resolved sensor layout instead of a rendered image. Existing plugin detectors do not implement it and keep their current call path. A second optional interface, `IStarDetectionProvenance`, records which detector and measurement version produced a result.

Version 4 does not adopt the optional form. It uses both interfaces as models for one frame-based detector contract, see [star-detection-in-the-pixel-core](../04-target-design/star-detection-in-the-pixel-core.md).

## The benchmark suite and the v1 fingerprints

The branch extends `NINA.Benchmark` with production workloads for both detectors and a per-frame runner. `StarDetectionV1Baseline.json` stores 84 v1 results: 24 mono exposures and 4 synthetic frames at 3 sensitivities. All 84 still match after v2 integration.

On the branch, those fingerprints are the equality gate for any change that claims to leave v1 untouched. NINA v1 does not run on version 4, so this design uses them as comparison data when v2 is validated against v1, see [m8-version-4-release-gates](../05-milestones/m8-version-4-release-gates.md).

## Measured v2 results and the gates still open

On the same Ryzen machine, the complete annotated-preview workflow on a 26 MP sparse frame takes 1,438 ms with v1 at High sensitivity and 536 ms with v2, a ratio of 0.37. Managed allocation for a 6.5 MP frame drops from 200 MB to 3.4 MB.

The branch documents state that release validation has not passed. 5 gates remain open:

- **CFA accuracy**: median HFR error on synthetic CFA frames is 3.00% for v2 against 2.66% for v1
- **Small-frame memory**: private bytes rise by 7% to 8% in 2 small-frame workloads
- **Mono timing**: flagged regressions on the original mono sample are unconfirmed
- **Real labels**: no independently labeled real frames exist
- **Focus sweeps and hardware**: no recorded autofocus sweep and no run on a modest acquisition PC exist
