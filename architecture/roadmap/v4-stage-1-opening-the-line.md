---
title: Roadmap entries for version 4, stage 1, opening the line
tags:
  - roadmap
  - version-4
  - stage-1
area: roadmap
status: active
contentType: Reference
---

# Roadmap entries for version 4, stage 1, opening the line

Eleven entries open the version 4 line. They start when 3.x has moved to its release branch and `develop` is version 4. The stage sets the data folder, the plugin folder and the migration framework, makes the upgrade from 3.x seamless, replaces `Properties.Settings`, makes the 2 solution-wide mechanical changes before files start to move, opens the project for the application layer and creates the pixel core. Each entry is meant to be one pull request. [00-Roadmap-Index](00-Roadmap-Index.md) has the status of every entry.

## Why the mechanical changes come first

Two entries, V05 and V06, touch files in every project. They are placed here and not in the stage that converts each project, for one reason: after this stage, files move between assemblies, and a solution-wide rename that runs before the moves conflicts with nothing. [code-health-roadmap](../code-health/04-milestones/code-health-roadmap.md) names the milestones in which the remaining code health work happens.

## Data, settings and plugins

### V01: Open the version 4 line

- **Scope**: version 4.0.0, the plugin folder `4.0.0`, a path service that returns the `v4` data folders and the database file, in place of every path built in code, among them the 3.x database path in `NINA.Astrometry/DatabaseInteraction.cs:42`, and removal of the copy of plugins from an earlier folder and of the map of incompatible 3.x plugins, in place of which every plugin and manifest with a minimum application version below 4.0.0 is skipped
- **Sources**: decisions HD7 and HD10 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [h1-user-data-migration-and-settings-store](../headless-core/04-milestones/h1-user-data-migration-and-settings-store.md)
- **Depends on**: A1, P13, P24
- **Size**: M
- **Done when**: a version 4 build and a 3.x build start alternately on one machine, each with its own data and plugins, a version 4 session changes no file in the 3.x data folder, `NINA.sqlite` included, and application data paths come from the path service (remaining static utility fields on `CoreUtil` leave in V19)

### V65: Seamless upgrade from 3.x to version 4

- **Scope**: the upgrade of a 3.x installation through the update check, tested from end to end; the release notes in the update window that begin with the plugin change; the list of the 3.x plugins with their version 4 state after the first start; the publishing workflow writes to a channel only when the build has a higher version than the one offered; the tested way back to 3.x. No version 4 nightly is published before this entry is merged
- **Sources**: decision HD37 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [upgrade-from-3x](../headless-core/03-target-design/upgrade-from-3x.md)
- **Depends on**: V01, V02, V03, A7
- **Size**: M
- **Done when**: a 3.x installation with a profile and a plugin is upgraded through the update check on a clean machine, starts with the migrated profile and lists the plugin, and 3.x installed again finds its data as it was

### V02: Migration framework with corpus tests

- **Scope**: copy, staged migration on the stored form, validation by loading, the record of what was migrated, import on request, and the first step for path redirection
- **Sources**: decisions HD8 and HD34; [user-data-migration](../headless-core/03-target-design/user-data-migration.md)
- **Depends on**: V01, P07
- **Size**: L
- **Done when**: every corpus file migrates, 3.x files are byte-identical after a version 4 first start, and a damaged 3.x profile ends in a clear report and a usable start

### V03: Settings store replaces `Properties.Settings` in the host

- **Scope**: the store with one file per owner, atomic writes and a lock per section; the 15 host values moved; the import step for 3.x application settings (including `WindowPlacement` XML and WPF font settings); `System.Configuration` removed from the host (including `CoreUtil.SaveSettings` and `MicroCache` replacement for `System.Runtime.Caching`)
- **Sources**: decision HD9; [settings-store](../headless-core/03-target-design/settings-store.md)
- **Depends on**: V02, P08
- **Size**: L
- **Done when**: the dependency report shows 0 uses of `Properties.Settings` in the host, and a test that interrupts a write loads the previous file

### V04: Plugin settings sections and the import helper for 3.x values

- **Scope**: the settings section a plugin owns, and the helper that reads a plugin's section from a 3.x `user.config`; published as the first preview contract
- **Sources**: [settings-store](../headless-core/03-target-design/settings-store.md); [what-changes-for-plugin-authors](../headless-core/03-target-design/what-changes-for-plugin-authors.md)
- **Depends on**: V03
- **Size**: M
- **Done when**: a test plugin stores settings, imports its 3.x values once, and 2 plugins write concurrently without loss

## Solution-wide mechanical changes

### V05: One MVVM stack across the solution

- **Scope**: the MVVM Light copy (`GalaSoft`) and NINA's handwritten `RelayCommand` and `AsyncCommand` removed in favor of `CommunityToolkit.Mvvm` with explicit `[NotifyCanExecuteChangedFor]`/`NotifyCanExecuteChanged()` wiring and explicit command error handling; `RelayCommandExtensions.RegisterPropertyChangeNotification` removed or moved off `Application.Current.Dispatcher`; `BaseINPC` stays as a thin wrapper over `ObservableObject` and `SerializableINPC` stays for the 7 data-contract types with its `[Obsolete]` attribute removed (decision CD10)
- **Sources**: decisions CD10 and CD27 in [code-health-decision-log](../code-health/02-decisions/code-health-decision-log.md); [legacy-and-outdated-code-findings](../code-health/01-findings/legacy-and-outdated-code-findings.md)
- **Depends on**: V01, P23
- **Size**: M
- **Done when**: no file uses `GalaSoft`, no NINA-owned `RelayCommand` or `AsyncCommand` remains, and the WPF tests that instantiate views pass

### V06: Remove members marked obsolete outside the sequencer

- **Scope**: the obsolete members outside `NINA.Sequencer` (except `SerializableINPC`, whose `[Obsolete]` attribute leaves in V05 per CD10), among them the overloads without elevation, the raw converter choice and switch access by index; values that old profiles need become migration steps
- **Sources**: decision CD11; [legacy-and-outdated-code-findings](../code-health/01-findings/legacy-and-outdated-code-findings.md)
- **Depends on**: V02, V05
- **Size**: L
- **Done when**: no `[Obsolete]` attribute remains outside `NINA.Sequencer` and vendor SDK files, and the corpus still migrates

### V07: Build conventions for nullable and async code

- **Scope**: the agreed forms for bindings, imports and serialized types under project-wide nullable (CD3); the pinned threading analyzer rule set (`VSTHRD002`, `VSTHRD100`, `VSTHRD110`, `VSTHRD103`, `CS4014`, `CA2016`, excluding `VSTHRD200` per CD15) in every project at warning level; the `ConfigureAwait(false)` rule for headless libraries; the helper that observes a discarded task; the analyzer warnings for the catch rule
- **Sources**: decisions CD15 and CD18; [nullable-reference-types-plan](../code-health/03-target-rules/nullable-reference-types-plan.md); [async-and-threading-rules](../code-health/03-target-rules/async-and-threading-rules.md)
- **Depends on**: V01, P05
- **Size**: M
- **Done when**: the forms are written down in the repository, and the reports from P05 run with the analyzers of this entry

### V63: NINA.Application opens as an empty layer

- **Scope**: the project `NINA.Application` between `NINA.PlateSolving` and `NINA.WPF.Base`, without WPF, with nullable on and the analyzers of V07; its registration method, called by `NINA/Utility/IoCBindings.cs`; a build check that fails on a reference to a Windows-layer assembly. It targets `net10.0-windows` until its references are headless, and V41b switches it
- **Sources**: decisions HD14 and HD17 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [target-package-layout](../headless-core/03-target-design/target-package-layout.md); [headless-application-layer](../headless-core/03-target-design/headless-application-layer.md)
- **Depends on**: V07
- **Size**: M
- **Done when**: the application starts with one service registered from the new project, and a WPF type used in it fails the build

## Pixel core

### V08: Pixel core project with frame types, pool and leases

- **Scope**: `NINA.PixelCore` as a `net10.0` assembly after an API review; frame types, the injectable `IFramePool` contract with a writable rent phase that freezes to read-only leases, generation-guarded `Lease(string holder)` with a leak callback hook and per-delivery scoped views, with tests for misuse
- **Sources**: decisions D10, D25 and D28 in [decision-log](../image-pipeline/03-decisions/decision-log.md); [m1-pixel-core-assembly-and-primitives](../image-pipeline/05-milestones/m1-pixel-core-assembly-and-primitives.md)
- **Depends on**: V01
- **Size**: L
- **Done when**: the project builds for Windows and Linux, and a read after the end of a lease fails in a test build

### V09: Pixel core primitives, benchmarks and package

- **Scope**: the primitives for display and statistics, their benchmarks against the baseline, and the package with its own API baseline
- **Sources**: [m1-pixel-core-assembly-and-primitives](../image-pipeline/05-milestones/m1-pixel-core-assembly-and-primitives.md)
- **Depends on**: V08, P11
- **Size**: M
- **Done when**: the exit gates of `M1` hold
