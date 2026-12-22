---
title: Roadmap entries for version 4, stage 2, foundation
tags:
  - roadmap
  - version-4
  - stage-2
area: roadmap
status: active
contentType: Reference
---

# Roadmap entries for version 4, stage 2, foundation

Eighteen entries build the foundation. Two tracks run side by side until V25 joins them through V18: the foundation libraries `NINA.Core`, `NINA.Profile` and `NINA.Astrometry` become headless, and detection, stretch and rendering move onto the pixel core. At the end of the stage the Linux job runs, the failure contract exists and the Accord fork is gone. Each entry is meant to be one pull request. [00-Roadmap-Index](00-Roadmap-Index.md) has the status of every entry.

## Foundation libraries

Twelve entries cover milestone [h2-foundation-libraries](../headless-core/04-milestones/h2-foundation-libraries.md) and the code health work for the same projects.

### V10: UI seams with WPF implementations

- **Scope**: dispatcher (with explicit synchronization and concurrent headless tests for the queued default), notification sink, prompt with an unattended answer, file and folder dialog seam, and split dialog request (setup dialogs fail headless, operational status views no-op), each with a default and a WPF implementation (no `CommandManager` refresh seam per explicit CD10)
- **Sources**: [ui-seams](../headless-core/03-target-design/ui-seams.md)
- **Depends on**: V05
- **Size**: L
- **Done when**: in the WPF application notifications appear, file dialogs and message boxes work, and library code has no direct dispatcher call left in the 3 foundation projects

### V11: Neutral color, point and vector types

- **Scope**: the neutral types, conversion helpers in the Windows layer, and the migration step for colors stored in profiles
- **Sources**: [neutral-value-types](../headless-core/03-target-design/neutral-value-types.md); [persisted-and-public-wpf-types](../headless-core/01-current-state/persisted-and-public-wpf-types.md)
- **Depends on**: V02
- **Size**: L
- **Done when**: the corpus migrates with the color step and the migrated colors equal the source colors

### V12: Icons as path data with a headless catalog

- **Scope**: the neutral icon type, the icon catalog, and the 172 geometry resources converted to path data
- **Sources**: decision HD15 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [neutral-value-types](../headless-core/03-target-design/neutral-value-types.md)
- **Depends on**: V01, P08
- **Size**: L
- **Done when**: every icon renders the same as before in a visual comparison, and no entity contract returns a WPF geometry

### V13: Platform services and one native loader

- **Scope**: serial port discovery and system information as services with Windows implementations (`InvokeProcess` stays in `NINA` for `VersionCheckVM`); one loader on `NativeLibrary` resolving `External/<rid>/<folder>` from normalized OS and `ProcessArchitecture` (decision HD30) in place of the 3 copies; SOFA and NOVAS resolve on both systems
- **Sources**: [platform-services-and-native-libraries](../headless-core/03-target-design/platform-services-and-native-libraries.md)
- **Depends on**: V01, P09
- **Size**: M
- **Done when**: the astrometry reference tests pass on Windows and Linux with the same values

### V14a: Database layer on Microsoft.Data.Sqlite

- **Scope**: `NINADbContext` in `NINA.Core` and the queries in `NINA.Astrometry/DatabaseInteraction.cs` move together from Entity Framework 6 to `Microsoft.Data.Sqlite`, because neither builds without the other; public `GetContext()` is removed; a failing migration script is an error (decision HD29)
- **Sources**: decision HD29 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [platform-services-and-native-libraries](../headless-core/03-target-design/platform-services-and-native-libraries.md)
- **Depends on**: V02, P08
- **Size**: L
- **Done when**: no project references `EntityFramework` or `System.Data.SQLite`, and the 15 scripts and the catalog queries give the results of 3.x on the corpus databases

### V14b: NINA.Core becomes headless

- **Scope**: about 120 UI-only files move to `NINA.Core.WPF`; `ProfileService.xaml`, `Brushes.xaml` color bindings, `Logo_Nina.png` `<Resource>` and Windows `PostBuild` conditions are updated; `NINA.Core` targets `net10.0`; the headless test project is created. The types that plugin XAML names get their final assembly here, because a later move breaks plugin XAML (decision HD23)
- **Sources**: [foundation-libraries-inventory](../headless-core/01-current-state/foundation-libraries-inventory.md); [target-package-layout](../headless-core/03-target-design/target-package-layout.md)
- **Depends on**: V10, V11, V12, V13, V14a
- **Size**: XL
- **Done when**: `NINA.Core` targets `net10.0`, the dependency report shows 0 for it, and the WPF application passes the Windows suite

### V15: NINA.Profile and NINA.Astrometry become headless, and the Linux job starts

- **Scope**: no dispatcher or window in `NINA.Profile` (`IExtensibleDataObject` added on `Profile` and `ActiveProfile` resource hook moved out); instance signalling moves to the executable; 6 `NINA.Astrometry` converters move to `NINA.WPF.Base` (not `NINA.Core.WPF`); `SkyObjectBase.Image` and `HttpDownloadImageRequest` drop `BitmapSource`; the Linux job in CI
- **Sources**: [h2-foundation-libraries](../headless-core/04-milestones/h2-foundation-libraries.md); [enforcement-and-linux-ci](../headless-core/03-target-design/enforcement-and-linux-ci.md); decision CD10 in [code-health-decision-log](../code-health/02-decisions/code-health-decision-log.md)
- **Depends on**: V14b, V08
- **Size**: L
- **Done when**: the exit gates of `H2` hold

### V66: Replaceable clock in the foundation libraries

- **Scope**: the rule for time, waits and timers on `TimeProvider`; its registration; the analyzer rule that refuses direct reads and waits, as an error in converted projects; `NINA.Core`, `NINA.Profile` and `NINA.Astrometry` converted (58 direct reads)
- **Sources**: decision HD35 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [replaceable-clock](../headless-core/03-target-design/replaceable-clock.md)
- **Depends on**: V15
- **Size**: M
- **Done when**: a direct read of the time fails the build of the 3 projects, and a test of `CoreUtil.Wait` with a fixed clock ends without waiting in real time

### V16: Failure contract types and the notification boundary

- **Scope**: the exception type for device operations, and the command boundary that reports a failure through the notification seam and logs it. The other 3 boundaries follow with their layers: the poll loop in V33, the event fan-out in V30 and the sequence engine in V49
- **Sources**: decisions CD16 and CD17; [failure-handling-rules](../code-health/03-target-rules/failure-handling-rules.md)
- **Depends on**: V10
- **Size**: M
- **Done when**: the type is public in the headless core, and the command boundary reports an exception through the notification seam in a test

### V17: Nullable reference types in the foundation libraries

- **Scope**: project-wide `<Nullable>enable</Nullable>` with warnings as errors across `NINA.Core`, `NINA.Profile`, `NINA.Astrometry`, `NINA.Core.WPF` and `NINA.Core.Windows`, converting legacy internal files with no `#nullable disable` outside generated code (revised CD3 and CD27); the pinned threading analyzer rules (CD15) become errors in the 3 headless projects
- **Sources**: decisions CD3, CD15 and CD27; [nullable-reference-types-plan](../code-health/03-target-rules/nullable-reference-types-plan.md)
- **Depends on**: V15, V07
- **Size**: XL
- **Done when**: all 5 projects build with project-wide nullable warnings as errors and pinned threading diagnostics as errors in the 3 headless projects, and `!` operators are reported

### V18: Replace the Accord math and statistics packages

- **Scope**: each host use of `Accord`, `Accord.Math` and `Accord.Statistics` outside the imaging fork gets a replacement, with reference values for the numerical ones (removing the transitive `Accord.Statistics` dependency before V25 deletes `Accord.Imaging`)
- **Sources**: decision CD14; [accord-removal-stages](../image-pipeline/04-target-design/accord-removal-stages.md)
- **Depends on**: V14b
- **Size**: M
- **Done when**: no host project references `Accord`, `Accord.Math` or `Accord.Statistics` (only the imaging fork remains until V25 deletes it), and the reference tests for interpolation and fitting pass with documented tolerances

### V19: Split `CoreUtil`, and logging and HTTP on measured numbers

- **Scope**: `CoreUtil` divided by responsibility without mutable public static fields; the logger sinks and eager formatting; one shared HTTP client. The 2 optimizations are done only if their benchmark confirms the cost
- **Sources**: decision CD28; [legacy-and-outdated-code-findings](../code-health/01-findings/legacy-and-outdated-code-findings.md); [optimization-candidates](../code-health/01-findings/optimization-candidates.md)
- **Depends on**: V14b, P12
- **Size**: M
- **Done when**: each of the 2 candidates has a measurement and a decision recorded, and no public static mutable field remains in the former `CoreUtil`

## Detection and rendering on the pixel core

Six entries cover milestones `M2`, `M3` and `M7` of the image pipeline plan. V20 to V24 need only the pixel core from stage 1; V25 also depends on V18 so `Accord.Statistics` host callers leave before the fork is deleted.

### V20: NINA v2 star detection in the pixel core

- **Scope**: the detector with its tests and benchmarks, taken from the existing branch where useful
- **Sources**: [m2-star-detection-in-the-pixel-core](../image-pipeline/05-milestones/m2-star-detection-in-the-pixel-core.md)
- **Depends on**: V09, P10
- **Size**: L
- **Done when**: the detector passes the ported tests and the benchmark meets the gate threshold from P10

### V21: Frame-based detector contract, and NINA v1 leaves

- **Scope**: the new detector contract under its new name (including `DetectedStar.BoundingBox`), the built-in binding, analysis before rendering, autofocus on the new detector, and deletion of NINA v1 and of the rendered-bitmap contract (`DetectionUtility` and `ImageUtility.Convert16BppTo8Bpp` stay until V25 because `ContrastDetection`, `BahtinovAnalysis` and `StarAnnotator` still call them)
- **Sources**: decisions D24 and D27 in [decision-log](../image-pipeline/03-decisions/decision-log.md); [m2-star-detection-in-the-pixel-core](../image-pipeline/05-milestones/m2-star-detection-in-the-pixel-core.md)
- **Depends on**: V20
- **Size**: L
- **Done when**: the exit gates of `M2` hold

### V22: Stretch and debayer on arrays

- **Scope**: both operations work on frame arrays in the pixel core, with hash equality for mono stretch and documented tolerances for color stretch after the new debayer
- **Sources**: [m3-array-native-render-stretch-and-debayer](../image-pipeline/05-milestones/m3-array-native-render-stretch-and-debayer.md)
- **Depends on**: V21, P10
- **Size**: L
- **Done when**: output equals the reference data from P10 within the stated tolerance, and the benchmarks meet their thresholds

### V23: Rendering into core buffers

- **Scope**: one render path into core buffers, pooled statistics and tables, and removal of the forced collection
- **Sources**: [m3-array-native-render-stretch-and-debayer](../image-pipeline/05-milestones/m3-array-native-render-stretch-and-debayer.md)
- **Depends on**: V22
- **Size**: L
- **Done when**: the exit gates of `M3` hold

### V24: Edge, line and contrast analysis in the pixel core

- **Scope**: edge and line detection, the Bahtinov analysis and the contrast measures on the core
- **Sources**: [m7-accord-imaging-fork-removal](../image-pipeline/05-milestones/m7-accord-imaging-fork-removal.md)
- **Depends on**: V09, P10
- **Size**: L
- **Done when**: each analysis reproduces its reference values

### V25: Last callers of the Accord fork, and the fork leaves

- **Scope**: sky survey image adjustment (including `CacheSkySurveyImageFactory`), `DetectionUtility`, `ImageUtility.Convert16BppTo8Bpp` and star annotator grayscale on the core; deletion of the fork and PostBuild `xcopy` steps for `Accord.Imaging.dll`; the metadata scan test confirming zero Accord references across the solution
- **Sources**: [m7-accord-imaging-fork-removal](../image-pipeline/05-milestones/m7-accord-imaging-fork-removal.md)
- **Depends on**: V18, V23, V24
- **Size**: L
- **Done when**: the exit gates of `M7` hold
