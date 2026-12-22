---
title: "H2: NINA.Core, NINA.Profile and NINA.Astrometry become platform-neutral"
tags:
  - milestones
  - h2
  - foundation
area: milestones
status: active
contentType: How-to
---

# H2: NINA.Core, NINA.Profile and NINA.Astrometry become platform-neutral

H2 converts the 3 libraries at the bottom of the reference chain to `net10.0`. It builds the seams and neutral value types that every later milestone uses, creates `NINA.Core.WPF` for the UI-only types and starts the Linux job in CI. It is the largest milestone by file count, and most of it is moving files. Its work items, with the checks that complete each one, are tracked in [h2-work-items](../../work-items/h2/h2-work-items.md).

## Goal

The foundation compiles and its tests pass on Linux, and the WPF application behaves as before through the WPF implementations of the seams.

## Entry criteria

Three criteria:

- **H1 is done**
- **The H0 native builds exist**: SOFA and NOVAS for `linux-x64`
- **The pixel core project exists** (V08), because `NINA.Astrometry` references it

## Deliverables

Eleven deliverables, designed in [ui-seams](../03-target-design/ui-seams.md), [neutral-value-types](../03-target-design/neutral-value-types.md), [platform-services-and-native-libraries](../03-target-design/platform-services-and-native-libraries.md) and [replaceable-clock](../03-target-design/replaceable-clock.md):

- **Windows view assemblies**: about 120 UI-only files from `NINA.Core` move to `NINA.Core.WPF`, and the 6 `NINA.Astrometry` converters (all 6 call `NINA.Astrometry.AstroUtil`) move to `NINA.WPF.Base` so `NINA.Core.WPF` references only `NINA.Core`, see [foundation-libraries-inventory](../01-current-state/foundation-libraries-inventory.md)
- **Seams**: dispatcher (with concurrent background-mutation tests for the queued default), notification sink, prompt, split dialog request (setup dialogs fail headless, operational status views no-op) and file and folder dialog seam, each with a default and a WPF implementation; handwritten `RelayCommand` and `AsyncCommand` leave in favor of `CommunityToolkit.Mvvm` with explicit `[NotifyCanExecuteChangedFor]` and `NotifyCanExecuteChanged()` wiring (decision CD10)
- **Neutral types and image handoff**: color, point and vectors, with conversion helpers in the Windows layer; `NINA.Astrometry` references `NINA.PixelCore` for `SkyObjectBase.Image`, and `HttpDownloadImageRequest` moves to `NINA.Image` (or returns raw `byte[]` in `NINA.Core`)
- **Icon data**: the neutral icon type, a headless icon catalog and the 172 geometry resources converted to path data (decision HD15)
- **Platform services**: serial port discovery and system information, with Windows implementations in `NINA.Core.Windows` (working name); `InvokeProcess` moves to the `NINA` executable
- **Native loader**: one loader on `NativeLibrary` resolving `External/<rid>/<folder>` from `OperatingSystem.Is*()` and `RuntimeInformation.ProcessArchitecture` (decision HD30); SOFA and NOVAS resolve on both systems
- **Database**: `NINADbContext` migrates from Entity Framework 6 and `System.Data.SQLite` to `Microsoft.Data.Sqlite`, and `NINA.Astrometry/DatabaseInteraction.cs` rewrites its LINQ queries and removes public `NINADbContext GetContext()` (`NINA.Astrometry/DatabaseInteraction.cs:49`, decision HD29)
- **Profile and project fixes**: no dispatcher, window or `Application.Current.Resources["ActiveProfile"]` write (`NINA.Profile/ProfileService.cs:320`) in `NINA.Profile`; `ProfileService.xaml` and `Brushes.xaml` bind through the Windows layer; `NINA.Profile/Profile.cs:59` implements `IExtensibleDataObject`; instance signalling moves to the executable; color migration step added
- **Build portability**: `Resources/Logo_Nina.png` (`<Resource>` in `NINA.Core/NINA.Core.csproj:81`) moves to the Windows layer or an embedded resource, and `PostBuild` events in `NINA.Core`, `NINA.Profile` and `NINA.Astrometry` are guarded by `Condition="'$(OS)' == 'Windows_NT'"`
- **Clock**: time, waits and timers of the 3 projects come from `TimeProvider`, and an analyzer rule refuses direct reads
- **CI**: the headless test project, the Linux job and the analyzers from [enforcement-and-linux-ci](../03-target-design/enforcement-and-linux-ci.md)

## Order of work

The work has a natural order inside the milestone:

1. Move UI-only files to `NINA.Core.WPF`; nothing changes in behavior
2. Add the seams and switch call sites to them
3. Replace the value types and add the migration step for colors
4. Switch the 3 projects to `net10.0` and fix what the compiler reports
5. Move tests to the headless project and turn the Linux job on

Steps 1 and 2 keep the application working at every commit. Step 4 is where the target framework begins to enforce the result.

## Exit gates

H2 is done when 7 things hold:

- **Target**: the 3 projects target `net10.0` and the dependency report shows 0 for each
- **Linux**: the headless tests of the 3 projects pass on the Linux job, including the SOFA and NOVAS reference tests
- **Database**: `Microsoft.Data.Sqlite` runs the 15 migration scripts and catalog queries on Windows and Linux (decision HD29)
- **Astrometry values unchanged**: the reference tests produce the same values on both systems, within the tolerances the tests already state
- **WPF application**: commands enable and disable, notifications appear and message boxes work, checked with the existing WPF tests and by hand
- **Profiles**: the corpus migrates with the color step, and the migrated colors equal the source colors
- **Analyzers**: active as errors in the 3 projects

## Risks

- **Explicit command notifications**: moving off `CommandManager.RequerySuggested` to `CommunityToolkit.Mvvm` (decision CD10) means a missing `[NotifyCanExecuteChangedFor]` or `NotifyCanExecuteChanged()` leaves a button disabled; see HR8 in [headless-risks](../05-open-items/headless-risks.md)
- **Thread assumptions**: code that relied on the WPF synchronization context can change order; the dispatcher seam is used where order matters
- **Size**: the milestone touches several hundred files; moving files first keeps the reviewable part small
