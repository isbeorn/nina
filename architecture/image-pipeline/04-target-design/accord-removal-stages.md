---
title: How NINA stops depending on Accord in two stages
tags:
  - target-design
  - accord
  - dependencies
area: target-design
status: active
contentType: Conceptual
---

# How NINA stops depending on Accord in two stages

Accord leaves NINA in two stages on the version 4 line. Stage 1 replaces every caller of the in-repo `Accord.Imaging` fork and then deletes the fork. Stage 2 replaces the math and statistics packages, after which no Accord assembly ships. Each caller is deleted in the milestone that builds its replacement, with no release in between that keeps both. Decisions D3 and D24 in [decision-log](../03-decisions/decision-log.md) set this; [accord-usage-inventory](../02-current-state/accord-usage-inventory.md) lists what each stage touches.

## Stage 1: the imaging fork

Every imaging call site in host code moves to the pixel core, and the code that called the fork is deleted in the same milestone:

| Area | Milestone | Replaced by | Deleted with it |
| --- | --- | --- | --- |
| Star detection | [m2-star-detection-in-the-pixel-core](../05-milestones/m2-star-detection-in-the-pixel-core.md) | NINA v2 in the pixel core | NINA v1, `NoBlurCannyEdgeDetector`, the `Accord.Point` and `System.Drawing.Rectangle` contract members |
| Stretch | [m3-array-native-render-stretch-and-debayer](../05-milestones/m3-array-native-render-stretch-and-debayer.md) | Table application on arrays | `ColorRemappingGeneral` |
| Debayer | `M3` | Core debayer | `BayerFilter16bpp` |
| Bahtinov analysis | [m7-accord-imaging-fork-removal](../05-milestones/m7-accord-imaging-fork-removal.md) | Core edge and line detection | The bitmap-based analysis |
| Contrast detection | `M7` | Core contrast measures | The filter-based measures |
| Sky survey image adjustment | `M7` | Core statistics and a brightness and contrast table | The 3 Accord calls |
| Star annotator grayscale and shared helpers | `M7` | UI viewport overlays (`M5`), optional `Magick.NET-Q16` rasterization (HD31) or core grayscale | `Grayscale` call, `DetectionUtility`, `ImageUtility.Convert16BppTo8Bpp` |

`DetectionUtility` and `ImageUtility.Convert16BppTo8Bpp` stay until `M7` because `ContrastDetection`, `BahtinovAnalysis` and `StarAnnotator` (`StarAnnotator.cs:53`) still call them after `M2`.

The replacements are new implementations with their own reference tests. They are not required to match Accord's output bit for bit (decision D5). The values that have to stay equal or within a tolerance are listed in [plugin-compatibility-rules](plugin-compatibility-rules.md).

`M7` then deletes the fork itself: the project with its 288 files, the package `NINA.Accord.Imaging`, the installer component for `Accord.Imaging.dll` and the PostBuild `xcopy` steps for `Accord.Imaging.dll` in `NINA.Image/NINA.Image.csproj:73` and `NINA.WPF.Base/NINA.WPF.Base.csproj:84`.

The `Accord.Point` type lives in `Accord.dll`, not in the fork. Its 3 contract members leave in `M2` with the detector contract, so no pipeline contract references an Accord type after that milestone.

## How stage 1 is verified

A metadata scan proves completion. A test reads the type references of each host assembly, the same way the plugin scan in [plugin-facing-contracts](../02-current-state/plugin-facing-contracts.md) does, and fails on any reference into `Accord.Imaging`.

The test has no list of permitted types, because version 4 keeps no caller. It runs in the test suite from `M7` onward.

## Stage 2: math and statistics packages

The NuGet packages `Accord`, `Accord.Math` and `Accord.Statistics` serve code outside the image pipeline. Decision CD14 in [code-health-decision-log](../../code-health/02-decisions/code-health-decision-log.md) replaces all 3 packages before version 4.0, scheduled in roadmap entry V18 (`C5-05` in [code-health-roadmap](../../code-health/04-milestones/code-health-roadmap.md) and [00-Roadmap-Index](../../roadmap/00-Roadmap-Index.md)).

One build dependency orders Stage 2 before the end of Stage 1: `Accord.Imaging/Accord.Imaging (NETStandard).csproj:36` is currently the sole project referencing `Accord.Statistics`, and host code in `NINA.WPF.Base`, `NINA.Equipment` and `NINA.Sequencer` reaches `Accord.Statistics` transitively through that project reference. V18 therefore replaces host `Accord.Statistics` callers before `M7` (V25) deletes the `Accord.Imaging` fork.

The uses are few and specific:

- **Least-squares fits and statistics**: linear, polynomial, one nonlinear fit with Levenberg-Marquardt and `StandardDeviation` (`GaussianFitting.cs:71`), for autofocus curves and trend detection
- **A normal distribution**: for dither offsets
- **Vector and matrix types**: `Vector3` and `Matrix4x4` for dome geometry, which `System.Numerics` also defines
- **One interpolation helper**: for the custom horizon

These computations decide focus position and dome slit alignment. Each replacement needs reference values from the current implementation before it changes, following the numerical rules in `AGENTS.md`.

When V18 and `M7` (V25) complete, all 5 Accord assemblies, their installer components and their license entries leave before version 4.0.

## What this means for plugins

Fifteen published plugins targeting 3.x reference Accord types today ([published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md)); 4 of them were installed on the development PC in [plugin-facing-contracts](../02-current-state/plugin-facing-contracts.md). No plugin folder on the development PC contains an Accord DLL, so in 3.x these plugins bind to the host's copies.

Every plugin is rebuilt for version 4 (decision D22). In that port a plugin that still needs an Accord type handles it in one of two ways:

- **Replace the use**: with a pixel core module, with `System.Numerics` or with the plugin's own code
- **Ship the assembly**: the fork is licensed under the LGPL, and the math packages are public NuGet packages, so a plugin can bundle a copy

A version 4 plugin must not rely on an Accord assembly from the host, even while stage 2 is in progress and the host still ships the math packages. Decision D29 in [decision-log](../03-decisions/decision-log.md) sets that rule for every third-party assembly, see [plugin-compatibility-rules](plugin-compatibility-rules.md).

## Why the imaging fork belongs to the pipeline track

Two reasons put the imaging fork on the pipeline track first:

- **It is on the measured hot path**: the fork's filters take 331 ms of thread time per frame in the baseline
- **The replacement exists**: NINA v2 already runs without it, and the pipeline needs array-native stretch and debayer anyway

The math packages are binaries at version 3.8.2-alpha with no source in the repository. Stage 2 runs in parallel on the foundation track as V18 (`C5-05`) and completes before V25 deletes the imaging fork and its transitive `Accord.Statistics` reference.
