---
title: Open questions that block or shape the redesign
tags:
  - open-items
  - questions
area: open-items
status: active
contentType: Reference
---

# Open questions that block or shape the redesign

No owner decision blocks a milestone; [decision-log](../03-decisions/decision-log.md) records all 29. The second decision round on 2026-12-20 closed the proposals that came with the version 4 rework. This page lists what is still open in 7 groups: design details, contract rules, inferences, missing measurements, missing test inputs, the plugin scan and sample depth. Each entry names what depends on the answer. Remove an entry when it is answered and record the answer in the note that needed it.

## What the second decision round closed

Twelve proposals stood here before. They are listed once so that a reader of an older copy finds where each went:

| Former proposal | Outcome |
| --- | --- |
| A frame's samples are valid during a handler; keeping them needs a lease or a copy | Decided, D25 |
| Frame buffers are pooled only if a capture shows the gain | Replaced by D25: pooled from version 4.0 |
| `IRenderedImage` leaves without a successor type | Decided, D26 |
| Prepare returns the analyzed frame; the save request takes no prepare task | Decided, D26 |
| `IImagingMediator.SetImage` takes a core image buffer | Decided, D26 |
| The detector contract keeps the name `IStarDetection` | Rejected by D27: the contract gets a new name |
| `M3` follows `M2`, and `M6` follows `M5` | Stays the plan, see [roadmap](../05-milestones/roadmap.md) |
| v1 results for comparisons come from a 3.x build, checked against the 84 fingerprints | Stays the plan, see [m8-version-4-release-gates](../05-milestones/m8-version-4-release-gates.md) |
| A port of one event consumer and one detector plugin as minimum evidence | Dropped by D29 (HD20): no port gate exists |
| A plugin ships its own third-party assemblies | Decided, D29 (HD19) |
| A breaking pixel core change needs a new major package version | Replaced by D28 and D29: the package has NINA's version, and a small break in a minor version is possible where a gap is found |
| Which promise the plugin-facing packages make within 4.x | Decided, D29 (HD18): planned stability, with a small break in a minor version where a gap is found |

## Design details that a milestone settles

These 14 points have a direction and no final shape. Each is settled in the milestone named:

| Point | Direction so far | Settled in |
| --- | --- | --- |
| Permanent location of the capture script and analyzer | A tools folder in the repository | `M0` |
| API difference tool, and whether it also serves as the pixel core's API baseline | Try package validation against the 3.x packages first | `M0` |
| Pixel core buffer type, frame pool and lease types: names and members | Decision D25 sets the rule; the sketch is in [memory-and-buffer-ownership](../04-target-design/memory-and-buffer-ownership.md) | `M1` |
| Mechanism that makes a read after release fail | A per-delivery scoped view with a generation token, backed by a memory manager | `M1` |
| Detector contract: final name, member shapes, how provenance is expressed | Proposed name `IFrameStarDetector` (decision D27); frame in, result with core point and rectangle types out | `M1` for the name, `M2` for the members |
| Prepare and save entry points: member names and parameters | Decision D26 sets the shapes, with capture token and `CaptureIntent` correlation | `M4` |
| Pool numbers: free buffers kept, idle period, lease count that triggers the warning | 5 kept buffers with the default save queue size; the rest from a capture | `M4` |
| Whether one holder's leases get a hard limit | A warning first; a limit only if captures show holders that grow without bound | `M4` |
| Viewport control: scaling mode beyond 100%, pan margin size, request cancellation | See [display-and-ui-thread](../04-target-design/display-and-ui-thread.md) | `M5` |
| Annotator contract | UI viewport overlays (`M5`) plus optional `Magick.NET-Q16` off-screen rasterization (HD31) | `M5`, `M6` |
| `ImageSaved` queue limit and warning length | From measured handler times and frame sizes | `M6` |
| Result shape of Bahtinov analysis without a bitmap | Line geometry and focus error with core types | `M7` |
| Mapping of the profile's detection settings to NINA v2 parameters | Each setting mapped or dropped with a reason | `M8` |
| Where the plugin author guide is published | With the version 4 plugin documentation | `M8` |

Accord stage 2 (replacing `Accord`, `Accord.Math` and `Accord.Statistics`) is closed as an open question: decision CD14 in [code-health-decision-log](../../code-health/02-decisions/code-health-decision-log.md) schedules it before version 4.0 as roadmap entry V18 (`C5-05`), ahead of `M7` (V25).

## Contract rules that version 4 has to state

In 3.x these 3 points were unanswered questions about existing behavior. In version 4 each becomes a rule that the contract states:

| Point | Rule in the design | State |
| --- | --- | --- |
| How long a consumer may read a frame's samples | During the handler; longer with a lease or a copy | Decided, D25 |
| Which thread runs an `ImageSaved` handler | A pool thread, never the UI thread, one call at a time per subscriber | Follows from decision D18 |
| What minimum size the preview buffer on event arguments guarantees | A stated minimum width | Not yet specified; the built-in thumbnail needs 100 pixels |

## Inferences to verify

These 3 statements appear in the notes as inferences. Each needs one check:

| Inference | How to verify |
| --- | --- |
| The lock that `AddThumbnail` waits on is held by a plugin encoding the same bitmap | Capture with contention events, or repeat without plugins |
| Per-frame growth of WPF elements comes from history charts and the thumbnail strip | Heap snapshot with retention paths after 1,000 frames |
| A profile that names a detector that is not installed uses the default detector on every code path | The profile test in `M2`; the fallback was read in `GetBehavior` only |

## Measurements the first capture did not take

The baseline is one configuration on one machine. These 8 gaps limit which numbers the design may cite; [m0-safety-net-and-baselines](../05-milestones/m0-safety-net-and-baselines.md) schedules them:

- **With a frame-based detector selected**: the baseline ran NINA v1
- **Without plugins**: NINA's own UI-thread share, handler time and heap growth; this is the state version 4 starts in
- **Without the cached simulator frame**: per-frame allocation, conversion and statistics, see [camera-buffer-paths](../02-current-state/camera-buffer-paths.md)
- **Color frames**: debayer and the 48-bit path
- **Live view and autofocus**: display-only throughput and the detector path outside prepare
- **Other file formats**: XISF, compressed FITS and TIFF write times
- **A modest acquisition PC**: the first capture ran on the development PC, not on the hardware class that users run at the telescope
- **A longer run**: a third heap snapshot to separate bounded history from slow growth

## Inputs that do not exist yet

Four test inputs are missing and block gates:

- **Bahtinov mask frames**: the repository has none; `M7` needs real ones for its gate
- **Focus runs for contrast autofocus**: `M7` compares best-focus positions on recorded runs
- **Reference frames with known star positions**: hand-labeled or catalog-matched; the owner records a first set and nightly testers add more; `M8` depends on them
- **Focus sweeps with v1 results from 3.x**: on mono and one-shot-color cameras, from the same sources; `M8` depends on them

A fifth input comes from outside this vault: 3.x profile fixtures for the migration tests in `M8`, with NINA v1 selected, with a plugin detector selected and with no selection.

## Which plugins use the pipeline contracts

Closed on 2026-12-20 by [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md), which scanned both assembly metadata and compiled XAML (`XamlScan.cs`) across all 127 published plugins that target 3.x. Sixty-three plugins use at least one member of the removal list, 51 subscribe to an image event, 4 implement the detector contract and 15 reference Accord types. No gate depends on these numbers (decision D29); they show which authors the preview packages matter to most.

## Depth beyond 16 bits

The 32-bit experiment raises 3 design questions that have no consumer yet and therefore no deadline:

- **Module coverage**: which pixel core modules need an `int` path first; statistics and stretch are the minimum for display
- **Histogram shape**: a 65,536-bin histogram does not cover 32-bit samples; the bin strategy is undecided
- **Contract shape**: `IImageArray.FlatArrayInt` already exists at `NINA.Image/Interfaces/IImageArray.cs:19`; the open detail is its leased replacement shape once the 32-bit experiment has a consumer, see [events-and-plugin-fan-out](../04-target-design/events-and-plugin-fan-out.md)

Version 4.0 is the point from which the pixel core API is planned to stay (decisions D10, D28 and D29). If the `int` path is not designed by then, it should fit as an addition; a small break in a minor version is the fallback.
