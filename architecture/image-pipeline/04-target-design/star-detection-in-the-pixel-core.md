---
title: How star detection runs once NINA v2 lives in the pixel core
tags:
  - target-design
  - star-detection
  - pixel-core
area: target-design
status: active
contentType: Conceptual
---

# How star detection runs once NINA v2 lives in the pixel core

NINA v2 is built in the pixel core and is the only built-in detector of version 4. Every detector, built-in or plugin, implements one frame-based contract, so analysis never needs a bitmap. NINA v1 is not ported and is deleted on the version 4 line; it stays available in 3.x. The validation of v2 on real data is a gate of the version 4 release. This note implements decisions D6, D15, D24 and D27 in [decision-log](../03-decisions/decision-log.md) and builds on [prior-star-detection-work](../01-evidence/prior-star-detection-work.md).

## One detector contract

The selector returns one detector per profile, and the pipeline calls it with frame data:

| Element | In version 4 |
| --- | --- |
| Input | The frame with its layout, the detection parameters, progress and a cancellation token |
| Output | Stars and aggregates with pixel core point types |
| Provenance | Detector identity and measurement version, required on every result |
| Rendered-image input | None; `Detect(IRenderedImage, PixelFormat, ...)` is removed |
| Name | A new one; `IStarDetection` is removed. `IFrameStarDetector` is the proposed name |

The pipeline has one call path. It never renders or stretches an image for a detector, whether the detector is NINA v2 or a plugin.

`IRawStarDetection` and `IStarDetectionProvenance` on the v2 branch are the models. Under decision D16 the branch is source material, so the member shapes are settled in [m2-star-detection-in-the-pixel-core](../05-milestones/m2-star-detection-in-the-pixel-core.md). Decision D27 gives the contract a new name: source code of a 3.x detector plugin then fails with a missing type instead of a changed signature. The API review in `M1` settles the name.

## Why NINA v1 is not ported

An array-native v1 would have to reproduce the Accord filter chain bit for bit to return the values users know. That code would bind the pixel core to Accord's rounding and border handling.

The audit in [prior-star-detection-work](../01-evidence/prior-star-detection-work.md) lists 8 weaknesses of v1, among them its dependence on the display stretch. Version 4 does not keep them. A user who needs v1 results runs 3.x.

## How NINA v1 and the fork leave

Each piece is deleted when its replacement exists, on the version 4 line and without an intermediate release:

| Piece | Deleted in | When |
| --- | --- | --- |
| NINA v1 (`StarDetection`) and `NoBlurCannyEdgeDetector` | `M2` | NINA v2 passes its tests in the pixel core |
| The rendered-bitmap detector contract, `Accord.Point` members and `DetectedStar.BoundingBox` | `M2` | The frame-based contract exists |
| `DetectionUtility`, `ImageUtility.Convert16BppTo8Bpp` and the `Accord.Imaging` fork | [m7-accord-imaging-fork-removal](../05-milestones/m7-accord-imaging-fork-removal.md) | Its last callers (`ContrastDetection`, `BahtinovAnalysis`, `StarAnnotator`) are replaced, see [accord-removal-stages](accord-removal-stages.md) |

Between `M2` and the release, a version 4 nightly has no second built-in detector. [risks](../06-open-items/risks.md) records that as a risk with its containment.

## How NINA v2 is built in the core

The detector is written for the pixel core, to the goals in decision D5. The v2 branch supplies the algorithm, its tests and its benchmark workloads as a starting point (D16). Three things differ from the branch by design:

- **Types**: the core's frame, layout, rectangle and point types; no `System.Drawing`, no `IImageData`, no `SensorType`
- **Allocation**: bounded pyramid and tile scratch buffers from the core's scratch pool, with large frame-sized scratch buffers released synchronously at the end of each call (matching the peak-memory findings on `experiments/star-detection-v2`) rather than retained indefinitely across calls
- **Structure**: entry points and result types follow the API review in [pixel-core](pixel-core.md), not the branch's file layout

A class in `NINA.Image` implements the detector contract for NINA v2. It maps the detection settings of the profile to core parameters.

The branch's tests are ported and may change where the API changes. Accuracy and speed may not regress against the branch's recorded v2 results on its synthetic suites; that comparison is an exit gate of `M2`.

## What v2 has to show before version 4 is released

Five gates decide whether v2 is ready. They come from the v2 branch's open release gates, see [prior-star-detection-work](../01-evidence/prior-star-detection-work.md); decision D15 sets how the accuracy gates close. The pass criterion of each gate is a number that is written into the validation record before the run:

| Gate | State | How it closes |
| --- | --- | --- |
| HFR accuracy on color frames | Branch: 3.00% median error on synthetic CFA frames against 2.66% for v1 | Recorded focus sweeps from real one-shot-color cameras decide; the synthetic difference is not a gate by itself |
| Accuracy on real frames with independent labels | No labeled frames exist | The owner records a first set; nightly testers add coverage |
| Focus sweeps against v1 | Not run | As above, with v1 results from 3.x |
| Memory and time against v1 | Branch: private memory 7% to 8% above v1 on small frames, mono timing flags open | Measured again on the pixel core implementation |
| A modest acquisition PC | Not run | One capture on that hardware class |

[m8-version-4-release-gates](../05-milestones/m8-version-4-release-gates.md) schedules the work. Data collection can start as soon as `M2` is in a nightly build.

## Where the v1 side of a comparison comes from

NINA v1 does not run on version 4, so every comparison needs v1 results from elsewhere. Two sources exist:

- **The 84 fingerprints**: stored v1 results for 24 mono exposures and 4 synthetic frames at 3 sensitivities, brought in by `M0` as comparison data
- **A 3.x build**: analyzes the same recorded frames and sweeps that v2 analyzes

The arrangement is a comparison tool that reads v1 results produced by a 3.x build and checks that build against the fingerprints first. `M8` builds it.

## What changes for users who move from 3.x

NINA v2 measures on linear data, so its HFR values differ from v1's for the same frame. Three places compare HFR across time:

- **Autofocus**: a run uses one detector throughout, so curves stay consistent within a run
- **HFR history and triggers**: a session runs on one version, so no step appears inside a session
- **Stored values**: file name patterns and plugin-side records from 3.x are not comparable with those from version 4

Every analysis result reports the detector identity and a measurement version, so a stored value can be traced to the measurement that produced it.

The user data migration moves every profile that uses the built-in NINA v1 to v2 and shows a one-time notice that HFR values change (decision D14). A profile that names a plugin detector keeps its selection and uses the default until that plugin is installed for version 4. The selection is stored under the contract's type name, so the migration also rewrites that key to the new contract name.

## What happens to analysis order in the pipeline

Detection runs before any rendering. The frame pipeline makes that order the rule: analysis first, then `ImagePrepared`, then presentation, see [frame-pipeline-orchestration](frame-pipeline-orchestration.md).

Annotation is a presentation step. On-screen star markers render as UI viewport overlays in `M5`, and optional off-screen pixel rasterization uses `Magick.NET-Q16` per revised decision HD31 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md).

## What this note does not decide

Two detection topics stay with their current owners:

- **Autofocus star tracking**: the v2 branch changes `AutoFocusVM`; this design adopts that change with the detector and adds nothing to it
- **Detector accuracy claims**: the validation record in `M8` owns them; no gate in this vault claims an accuracy improvement
