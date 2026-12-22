---
title: "Milestone 2: NINA v2 star detection in the pixel core"
tags:
  - milestones
  - m2
  - star-detection
area: milestones
status: active
contentType: Reference
---

# Milestone 2: NINA v2 star detection in the pixel core

Milestone 2 builds the NINA v2 detector in the pixel core and makes it the only built-in detector of version 4. It replaces the rendered-bitmap detector contract with one frame-based contract under a new name and deletes NINA v1 in the same milestone. Detection then runs before any rendering and creates no bitmap. This milestone implements decisions D24 and D27 in [decision-log](../03-decisions/decision-log.md). Its work items, with the checks that complete each one, are tracked in [m2-work-items](../../work-items/m2/m2-work-items.md).

## Goal and entry criteria

After `M2`, star detection in version 4 runs without the Accord filter chain and without full-frame bitmap copies, and the solution contains no NINA v1 code. One entry criterion applies: [m1-pixel-core-assembly-and-primitives](m1-pixel-core-assembly-and-primitives.md) is complete.

The branch `experiments/star-detection-v2` is source material for this milestone and does not need to merge (decision D16).

## Deliverables

### The detector in the pixel core

Write the detector for the core, starting from the branch's algorithm, see [star-detection-in-the-pixel-core](../04-target-design/star-detection-in-the-pixel-core.md):

- **Entry point**: frame, layout and parameters in; stars, aggregates and diagnostics out
- **Types**: the core's frame, layout, rectangle and point types
- **Allocation contract**: bounded pyramid and tile scratch buffers from the pool, with large frame-sized scratch buffers released synchronously per call (matching `experiments/star-detection-v2`); the result list is the only per-call allocation that survives the call
- **Structure**: stages as separate, testable units, shaped by the API review from `M1`

### Tests ported from the branch

Port the branch's unit tests and synthetic accuracy suites to the core API. Expectations stay; test code changes where the API changed.

### One frame-based detector contract

Delete `IStarDetection` with its `Detect(IRenderedImage, PixelFormat, ...)` member and add a contract with a new name that a detector plugin implements against frame data:

- **Input**: the frame with its layout, the detection parameters, progress and a cancellation token
- **Output**: a result with core point and rectangle types where `Accord.Point` and `System.Drawing.Rectangle` were, in `StarDetectionParams.MatchStarPositions`, `DetectedStar.Position`, `DetectedStar.BoundingBox` and `StarDetectionResult.BrightestStarPositions`
- **Provenance**: detector identity and measurement version are required members of the contract, not an optional interface
- **No second path**: the pipeline has no call path that renders or stretches an image for a detector

The branch's `IRawStarDetection` and `IStarDetectionProvenance` are the models. Decision D27 gives the contract a new name, so that source code of a 3.x detector plugin fails with a missing type. The proposed name is `IFrameStarDetector`; the API review in `M1` settles it, and the member shapes are settled here.

### The built-in detector binding

Add the class in `NINA.Image` that implements the contract for NINA v2. It maps the detection settings of the profile to core parameters and core results to the contract's result types.

### Deletion of NINA v1

Delete the detector and everything that exists only for it:

- **Detector**: `StarDetection` and its nested types
- **Edge detector**: `NoBlurCannyEdgeDetector`, one of the 3 Accord-derived public classes
- **Tests**: the v1 tests in `NINA.Test/Image`, replaced by the ported v2 suites

`DetectionUtility` and `ImageUtility.Convert16BppTo8Bpp` (`ImageUtility.cs:206`) stay until [m7-accord-imaging-fork-removal](m7-accord-imaging-fork-removal.md) because `ContrastDetection`, `BahtinovAnalysis` and `StarAnnotator` (`StarAnnotator.cs:53`) still call them after `M2`.

The selection is stored under the contract's type name (`NINA/Utility/PluggableBehaviorSelector.cs:43`), so the new name gives version 4 a new key. A profile that has no selection under that key, or that names NINA v1, resolves to the default detector, because the selector's `GetBehavior` returns the default for an unknown identity (`PluggableBehaviorSelector.cs:114-123`). That this holds on every code path is inferred until gate 6 proves it. The tested migration with its notice is part of [m8-version-4-release-gates](m8-version-4-release-gates.md).

### Analysis before rendering

Detection runs on the frame before any rendering, and the stretch is no longer forced for detection. The change is made in `ImageControlVM.PrepareImage`; [m4-frame-pipeline-and-save-decoupling](m4-frame-pipeline-and-save-decoupling.md) later moves this logic into the pipeline service.

### Autofocus with the new detector

Adopt the branch's change to star tracking in `AutoFocusVM` and verify one autofocus run on the simulator. Real focus sweeps are validation data for `M8`.

### Benchmarks

Record v2 on the pixel core for every workload from `M0`, next to the branch's v2 results and the stored v1 numbers.

## Exit gates

`M2` is complete when all 7 statements hold:

1. The ported v2 tests pass, and accuracy on the synthetic suites is at or better than the branch's recorded v2 results
2. A 300-frame trace shows no `Accord.Imaging` frame and no full-frame bitmap allocation during analysis
3. Detection time and allocation per workload are at or below the thresholds set in `M0`, which are no higher than the branch's recorded v2 results
4. The solution contains no NINA v1 code, and no signature in the detector contract references a WPF, `System.Drawing` or Accord type
5. A detector fixture in the test project implements the contract and runs through a sequence
6. A 3.x profile that names NINA v1 loads, and detection runs with NINA v2
7. The pixel core boundary test and its API baseline pass

## What changes for plugins

Detector plugins implement a different contract in version 4, under a different name. Five entries go to the removal list in [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md): the interface `IStarDetection` with its rendered-bitmap `Detect`, the 3 `Accord.Point` members, `DetectedStar.BoundingBox` (`System.Drawing.Rectangle`) the public class `StarDetection` and `NoBlurCannyEdgeDetector`.

## Risks specific to this milestone

Three risks need attention:

- **No fallback detector in the nightly**: from this milestone on, a version 4 nightly user cannot select v1; validation on real data closes only in `M8`, see [risks](../06-open-items/risks.md)
- **Different HFR values**: v2 measures on linear data; triggers and history compare values across a session and are checked in `M8`
- **A contract designed without detector authors**: 4 published plugins implement `IStarDetection` today (ExoPlanets, Hocus Focus, RGB HFR Analyzer and SpeckleInterferometry, see [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md)); the preview packages let their authors build against the contract before version 4.0, and no port is required (decision D29)

## What this milestone leaves for later

`M2` does not touch `ContrastDetection`, `BahtinovAnalysis` or the annotator contract. The collection of validation data can start as soon as this milestone is in a nightly build; it is tracked in `M8`.
