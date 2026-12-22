---
title: What changes for plugin authors in version 4
tags:
  - target-design
  - plugins
  - migration-guide
area: target-design
status: active
contentType: Reference
---

# What changes for plugin authors in version 4

Every plugin is rebuilt for version 4: the plugin folder is new, the packages are divided into headless and Windows-only ones, and contract members that used WPF types have changed. This note is the outline of the guide for plugin authors and the list of changes known so far from the headless plan. The image pipeline vault adds the image contracts. The guide itself is written during [h7-plugin-system](../04-milestones/h7-plugin-system.md). Preview packages start earlier, after `H1`, see [headless-roadmap](../04-milestones/headless-roadmap.md).

## What an author has to do

A port has 6 steps:

1. Set the manifest's minimum application version to 4.0.0
2. Reference the version 4 packages
3. Decide between one Windows-only assembly and a logic assembly with a separate UI assembly
4. Replace the changed contract members
5. Move application-scoped settings to the settings store
6. Publish to the repository for version 4

A 3.x release of the same plugin stays installable for 3.x users, because the two versions read different plugin folders (decision HD7 in [headless-decision-log](../02-decisions/headless-decision-log.md)).

## Packages and assemblies

A plugin references one of 2 entry packages, see [target-package-layout](target-package-layout.md):

| Plugin shape | References | Loads in |
| --- | --- | --- |
| One assembly with XAML | `NINA.Plugin.WPF` (working name) | The WPF application |
| Logic assembly, `net10.0` | `NINA.Plugin` | Any host |
| UI assembly beside a logic assembly | `NINA.Plugin.WPF` | The WPF application |

A plugin without its own UI, such as a set of sequence instructions with templates only, still needs the UI assembly for the templates. In a two-assembly plugin, the UI assembly declares its UI platform with the assembly attribute of decision HD26 and loads into the same `PluginAssemblyLoadContext` as its logic assembly. A single-assembly Windows-only plugin needs no attribute: the loader inspects DLL metadata with `PEReader` and `MetadataReader` without loading the assembly to skip Windows-only assemblies on Linux (decision HD13).

## Changed contract members

The headless plan changes these members. The full table with file locations is in [persisted-and-public-wpf-types](../01-current-state/persisted-and-public-wpf-types.md):

| Member | 3.x | Version 4 |
| --- | --- | --- |
| Entity and panel icon | `GeometryGroup` | Neutral path data |
| Sidebar lists of the sequencer factory | `ICollectionView` | Collection plus filter properties |
| Guider chart colors, plugin colors, color schema | WPF `Color` | Neutral color value |
| Projection and viewport values | WPF `Point`, `Vector`, `Vector3D` | Neutral point and vector types |
| Sky object, survey and thumbnail images | `BitmapSource` | Pixel buffer; headless compressed image and TIFF I/O uses `Magick.NET-Q16` (decision HD31) |
| Message box | Blocking call with WPF enums | Asynchronous prompt |
| Window service | WPF `ResizeMode`, `WindowStyle` | Split neutral dialog seam: interactive setup dialogs fail when headless; operational status views no-op cleanly |
| File and folder dialogs | Direct `Microsoft.Win32` dialogs and `CoreUtil.GetFilteredFileDialog` | Neutral file and folder dialog seam in `NINA.Core` |
| Notification | Static class in `NINA.Core` | Same calls; the window lives in the Windows layer |
| MGEN display and LED state | `System.Drawing` types | Neutral types (`NINA.MGEN` targets `net10.0`) |
| Database context | Public `NINADbContext` and `DatabaseInteraction.GetContext()` (`NINA.Astrometry/DatabaseInteraction.cs:49`) | Removed; direct `Microsoft.Data.Sqlite` access replaces Entity Framework 6 (decision HD29) |

## Changes from the code health plan

The code health plan adds changes that reach plugin code. All are decided, see [code-health-decision-log](../../code-health/02-decisions/code-health-decision-log.md):

| Area | 3.x | Version 4 | State |
| --- | --- | --- | --- |
| View model base and commands | MVVM Light copy (`GalaSoft`), NINA's `RelayCommand` and `AsyncCommand`, `BaseINPC` | `CommunityToolkit.Mvvm` replaces MVVM Light and handwritten commands with explicit `[NotifyCanExecuteChangedFor]` and `NotifyCanExecuteChanged()` wiring and explicit command error handling; `BaseINPC` stays as a thin `ObservableObject` wrapper | Decided, CD10 |
| `CoreUtil` static helper bag | Monolithic `CoreUtil` mixing files, processes, dialogs and settings | Split into focused domain helpers and platform services | Decided, CD28 |
| Members marked obsolete | Present with a warning | Removed; sequencer members after a review | Decided, CD11 |
| Device operations that fail | A result such as `false`, `null` or `-1` | A typed exception | Decided, CD16; [failure-handling-rules](../../code-health/03-target-rules/failure-handling-rules.md) |
| Device and driver interfaces | Synchronous members such as `StartExposure` | Async members with a cancellation token | Decided, CD23; [async-and-threading-rules](../../code-health/03-target-rules/async-and-threading-rules.md) |
| Callbacks from NINA | Thread not documented | A background thread, never the UI thread; a plugin dispatches itself | Decided, CD26 |
| Device state | Connected or not | A third state, not responding | Decided, CD24 |
| Failure notifications | Shown by the operation | Shown only by the boundary that handles the failure | Decided, CD17 |
| Triggers | No error behavior | The 4 error behaviors, with a default per trigger type | Decided, CD20 |

Every new assembly and every headless package enables project-wide `<Nullable>enable</Nullable>` with warnings as errors (decision CD3); only legacy Windows-only view and shell projects (`NINA`, `NINA.WPF.Base` and `NINA.CustomControlLibrary`) convert after 4.0. A plugin that has the feature on sees new warnings and no change in behavior, see [nullable-reference-types-plan](../../code-health/03-target-rules/nullable-reference-types-plan.md).

## XAML

Types that move into a Windows-layer assembly keep their namespace where possible. A XAML file changes the assembly part of its namespace declaration:

```xml
<!-- 3.x -->
xmlns:ns="clr-namespace:NINA.Core.Locale;assembly=NINA.Core"
<!-- version 4, working assembly name -->
xmlns:ns="clr-namespace:NINA.Core.Locale;assembly=NINA.Core.WPF"
```

The same applies to converters, validation rules and behaviors. The compiled XAML of 68 published plugins names `NINA.Sequencer`, 56 name `NINA.Core`, 51 name `NINA.CustomControlLibrary` and 32 name `NINA.WPF.Base`. By decision HD23 plugin XAML keeps naming the assembly, so the assembly of each type is settled before 4.0. [plugin-ui-contributions](plugin-ui-contributions.md) lists the view slots and the shared resources a plugin may rely on (decision HD22).

## Settings

A plugin stops using `Properties.Settings`, see [settings-store](settings-store.md):

- **Per-profile values**: the profile's plugin settings, as before
- **Application-wide values**: the plugin's section in the settings store
- **Old values**: one import call returns the plugin's 3.x section as name and value pairs

## Rules that hold from 4.0 on

Three rules apply to every version 4 plugin:

- **Own dependencies**: a plugin ships every third-party assembly it uses, apart from the NINA packages and the dependencies they declare publicly (decision HD19)
- **Planned stability**: contracts are meant to stay after 4.0; a minor version may contain a small break where a gap is found, and the release notes name it with the change a plugin needs (decision HD18)
- **Stable names for sequence instructions**: sequence files are shared with 3.x, so a plugin keeps its assembly name and the type names and stored property names of its instructions; a plugin that renames them supplies an upgrader, and its files no longer open in 3.x (decision HD11)

## Behavior without a user interface

A logic assembly may run in a host without a UI. Three rules follow for its code:

- **No static UI access**: no `Application.Current`, no dispatcher, no resource lookup
- **Prompts state their unattended answer**: a sequence must not wait for a click
- **File paths**: built with `Path.Combine`, and compared the way the file system compares

## How the list of changes is produced

The guide is not written from memory. Two generated inputs feed it:

- **Public API difference**: for each package, the public surface of version 4 compared with the last 3.x release, produced by tooling in [h0-guardrails-fixtures-and-spikes](../04-milestones/h0-guardrails-fixtures-and-spikes.md)
- **Ported built-in code**: each milestone ports NINA's own entities and view models first, and the edits it needed become guide examples

## Preview packages

Plugin authors need packages before the release. Version 4 nightly builds publish preview packages from the point where the contracts of a layer are settled, with a note which layers can still change. [headless-roadmap](../04-milestones/headless-roadmap.md) names the points.
