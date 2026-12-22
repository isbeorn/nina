---
title: Milestones for the image pipeline redesign and their exit gates
tags:
  - roadmap
  - milestones
area: milestones
status: active
contentType: Landing
---

# Milestones for the image pipeline redesign and their exit gates

Nine milestones, `M0` to `M8`, take the pipeline from today's structure to the target in [target-architecture](../04-target-design/target-architecture.md). All of them happen on the version 4 line and replace contracts directly: each milestone deletes what it replaces. `M8` holds the gates that the pipeline adds to the version 4 release. A milestone note is the plan for its work and changes when the work shows that it is wrong.

## Where the work happens

Decision D20 in [decision-log](../03-decisions/decision-log.md) puts every milestone on the version 4 line. Three rules follow:

- **Prework on 3.x**: 3.x keeps its pipeline, its contracts and NINA v1, and still receives fixes and small features on its release branch (D29); the prework entries of [v3-prework](../../roadmap/v3-prework.md) land on 3.x before the branch split, and none changes a pipeline contract: dead-code removal of `ImageSaveMediatorX86` (D19, P01), the reference data, benchmarks and lists of `M0` (P06, P10 and P11) and core driver plugins (HD16 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md))
- **Before `develop` is version 4**: other work lives on a feature branch; that covers these notes and code that does not need to merge yet
- **No plugin constraint inside the line**: version 4 starts with an empty plugin folder (D22), so a milestone that removes a contract breaks no installed plugin

The shared rules for the line are in [version-4-strategy](../../version-4-strategy.md).

## Dependency order

The milestones follow the unified sequence in [00-Roadmap-Index](../../roadmap/00-Roadmap-Index.md). `M7` (V24 and V25) starts after `M1`, waits for `M3` (V23) and `V18` (`Accord.Statistics` host replacement under CD14) and completes before `M5` (V28) replaces the image panel, before `M6` (V31) deletes `IRenderedImage` and `ImageUtility` bitmap methods and before `H3` (V36) makes `NINA.Image` headless.

```mermaid
flowchart LR
    M0["M0: safety net and baselines"] --> M1["M1: pixel core"]
    M1 --> M2["M2: NINA v2 in the core, v1 leaves"]
    M2 --> M3["M3: array-native render"]
    M3 --> M4["M4: frame pipeline, save"]
    M4 --> M5["M5: viewport panel"]
    M1 --> M7["M7: last Accord callers, fork leaves"]
    M3 --> M7
    V18["V18: Accord math and stats leave"] --> M7
    M5 --> M6["M6: events, neutral contracts"]
    M7 --> M5
    M7 --> M6
    M6 --> M8["M8: version 4 release gates"]
```

`M3` follows `M2` on purpose. Once NINA v1 and the rendered-bitmap detector contract are gone, no consumer needs a stretched full-resolution bitmap for analysis, so `M3` builds one render path instead of two. `M6` follows both `M5` and `M7` for the same kind of reason: `IRenderedImage` and the `ImageUtility` bitmap helpers can be deleted only after the viewport panel (`M5`) and all Accord imaging callers (`M7`) stop reading them, which also clears the way for `H3` (V36) to make `NINA.Image` headless. The serial order is the plan, not an open point.

## Summary of deliverables and gates

Open a milestone note for its task list and full gate definitions:

| Milestone | Depends on | Headline deliverables | Exit gates |
| --- | --- | --- | --- |
| [m0-safety-net-and-baselines](m0-safety-net-and-baselines.md) | Nothing; runs on 3.x as P01, P06, P10 and P11 | Reference data, v1 comparison data and benchmarks from the v2 branch, removal list, API difference tool, follow-up captures | Reference data stored; removal list checked in; baseline tables and thresholds recorded |
| [m1-pixel-core-assembly-and-primitives](m1-pixel-core-assembly-and-primitives.md) | `M0` | Public `net10.0` library after an API review: frame types, writable and read-only leases, `IFramePool`, statistics, stretch, debayer, preview, bounded scratch pooling | Reference tests pass; allocation assertions pass; lease and misuse tests pass; assembly references only the base class library |
| [m2-star-detection-in-the-pixel-core](m2-star-detection-in-the-pixel-core.md) | `M1` | NINA v2 built in the core; one frame-based detector contract under a new name; NINA v1 and `IStarDetection` deleted | Ported v2 tests pass, accuracy not below the branch; no bitmap created for analysis; no v1 code in the solution |
| [m3-array-native-render-stretch-and-debayer](m3-array-native-render-stretch-and-debayer.md) | `M2` | Stretch, debayer and statistics on arrays; Accord-derived stretch and debayer classes deleted; forced collection removed | One full-resolution bitmap per frame instead of 5 copies; 0 induced blocking collections; peak private bytes not above baseline |
| [m4-frame-pipeline-and-save-decoupling](m4-frame-pipeline-and-save-decoupling.md) | `M3` | Pipeline service in `NINA.Application` with designed entry points, DI-injected `IFramePool`, block-wise FITS writer, per-frame diagnostics | File hashes equal; event order test passes; save does not wait for presentation; frame period under the threshold; no frame-sized allocation per exposure; leak test passes |
| [m5-display-proxy-and-ui-thread](m5-display-proxy-and-ui-thread.md) | `M4`, `M7` | Viewport panel: capped preview at fit, visible region at original resolution when zoomed, UI star overlays; thumbnail from proxy; posted history updates | No full-frame conversion on the UI thread; UI busy share under the threshold; 100% zoom rendered buffer matches stretched reference |
| [m6-event-fan-out-and-neutral-contracts](m6-event-fan-out-and-neutral-contracts.md) | `M4`, `M5`, `M7` | Per-subscriber `ImageSaved` queues with a hard limit; async event payloads with frame, analysis and preview; `IRenderedImage` and bitmap members deleted; `Magick.NET-Q16` TIFF and codec hand-off; two-way conversion helpers | Order test passes; no pipeline contract signature references a WPF, GDI+ or Accord type; no full-resolution bitmap per frame |
| [m7-accord-imaging-fork-removal](m7-accord-imaging-fork-removal.md) | `M1` to start, `M3` and `V18` to finish | Bahtinov, contrast detection, sky survey and annotator off Accord; `DetectionUtility`, `Convert16BppTo8Bpp`, fork project, package, PostBuild `xcopy` and installer component deleted | Metadata scan finds no reference into `Accord.Imaging`; focus positions unchanged on recorded runs |
| [m8-version-4-release-gates](m8-version-4-release-gates.md) | `M6`, `M7`, validation data | v2 validated on real data, detector settings migrated in profiles, plugin author guide, final capture | Validation gates closed; migration tests pass on 3.x profiles; guide covers every removed member |

## Rules that apply to every milestone

Five rules hold from `M1` onward:

- **Delete what you replace**: a milestone ends without the code path it replaced; no second path stays for an old contract
- **Removal list stays current**: a change that removes or reshapes a public member updates the removal list and its migration entry in the same pull request, see [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md)
- **Reference before speed**: an operation has a reference test before anyone optimizes it
- **Measured gates**: every performance gate uses the capture method in [how-the-baseline-was-measured](../01-evidence/how-the-baseline-was-measured.md) or a BenchmarkDotNet workload, on the same machine as its baseline
- **One concern per change**: behavior-preserving changes and behavior changes never share a pull request

## What still blocks a milestone

No owner decision blocks a milestone; [decision-log](../03-decisions/decision-log.md) holds all 29. No plugin has to be ported for a milestone or for the release (D29). Three inputs outside the pipeline code block a milestone:

| Input | Blocks |
| --- | --- |
| `develop` becomes version 4, after the 3.x stable release | Merging any milestone |
| Labeled real frames and focus sweeps, including one-shot-color cameras, with v1 results from 3.x | `M8` |
| Bahtinov mask frames and contrast autofocus runs | `M7` |

## What a version 4 nightly user gets and when

Version 4 has one configuration: NINA v2 and neutral contracts. The gains arrive in this order:

| After | A user of the version 4 nightly gets |
| --- | --- |
| `M2` | Star detection without the Accord filter chain and without bitmap copies for analysis; HFR values from NINA v2 |
| `M3` | One full-resolution bitmap per frame instead of 5 copies; no forced collection pauses |
| `M4` | A save cycle that does not wait for the screen; a faster FITS write; no new frame buffer per exposure on converted camera paths |
| `M5` | A UI thread that does no pixel work; a zoomed view that updates at original resolution |
| `M6` | Ordered `ImageSaved` delivery; no full-resolution bitmap unless a consumer renders one |

A 3.x user gets none of this. Plugins appear in the version 4 nightly as their authors port them; the release does not wait for them, see [risks](../06-open-items/risks.md).

## Work that runs beside the milestones

Five topics follow from the design and have no milestone in this vault:

- **Accord stage 2**: replace the math and statistics packages (decision CD14 in [code-health-decision-log](../../code-health/02-decisions/code-health-decision-log.md), scheduled as roadmap entry V18 / `C5-05` before `M7` deletes the fork), see [accord-removal-stages](../04-target-design/accord-removal-stages.md)
- **Neutral file formats**: sample encoding in the pixel core behind a header model
- **Acquisition conversion**: an array-native transpose for ASCOM frames and removal of the unused allocation, after a capture measures that path; `M4` already rents the destination buffer from the pool
- **Frame access beyond 16 bits**: the contract for `int` samples, once the 32-bit experiment has a consumer
- **A platform-neutral `NINA.Image`**: milestone H3 of the headless plan, see [h3-image-library](../../headless-core/04-milestones/h3-image-library.md); this vault removes the WPF, GDI+ and Accord types from the pipeline contracts, which H3 builds on

## How progress is recorded

Each milestone note has a status in its frontmatter: `active` until its exit report sets it to `done`. When a milestone completes, add its measured gate values to the note and update the tables in [where-frame-time-goes](../01-evidence/where-frame-time-goes.md) with a dated column. The pull requests behind each milestone are tracked as entries on the board in [00-Roadmap-Index](../../roadmap/00-Roadmap-Index.md). The work items of each milestone, with their completion checks and evidence, are in [00-Work-Items-Index](../../work-items/00-Work-Items-Index.md).
