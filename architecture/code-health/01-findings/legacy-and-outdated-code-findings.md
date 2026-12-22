---
title: Historical and outdated code in the solution
tags:
  - findings
  - legacy
  - dependencies
  - code-health
area: findings
status: active
contentType: Reference
---

# Historical and outdated code in the solution

The solution contains 5 kinds of historical code: members it already marks as obsolete, compatibility paths for old versions, older framework APIs, dependencies that have a successor, and code nothing uses. The largest single item is not a file but a state: 3 MVVM stacks and 3 command types exist side by side. This page lists what the survey found in each kind, with what version 4 can do about it. Two limits apply. Code that reads old sequence files stays, because decision HD11 keeps that format. And a public type that nothing in the repository uses may still be used by a plugin.

## Members the code already marks as obsolete

Outside vendor SDK files and tests, 103 `[Obsolete]` attributes exist. Decision CD11 removes them in version 4; the 19 in `NINA.Sequencer` are reviewed against stored sequence files first:

| Project | Count | What they are |
| --- | ---: | --- |
| `NINA.Astrometry` | 38 | Overloads without an elevation parameter in `AstroUtil`, the rise and set classes and the coordinate types |
| `NINA.Sequencer` | 19 | Altitude loop and wait members, `ItemUtility` helpers, `ISequenceHasChanged` |
| `NINA.Core` | 12 | `AsyncCommand`, `IAsyncCommand`, `RelayCommand`, `SerializableINPC`, file type values |
| `NINA.Image` | 12 | 5 for the raw converter choice (LibRaw is always used) and 7 for `bitScaling` and `PositionAngle` |
| `NINA.Equipment` | 10 | Switch access by index, a telescope mediator overload |
| `NINA.Profile` | 8 | Flat device and application settings kept for old profiles |
| `NINA.WPF.Base`, `NINA.PlateSolving` | 4 | View model overloads, an orientation property |

Three of them are still in use by NINA itself: `AsyncCommand` appears in 44 files, `new RelayCommand` in 33, and `ISequenceHasChanged` is inherited by the instruction, condition and trigger interfaces. Suppressions for the obsolete warning exist in 10 files outside tests.

## Three MVVM stacks

View models use 3 implementations of the same idea:

| Stack | Size | State |
| --- | --- | --- |
| `BaseINPC` with `RaisePropertyChanged` | 128 deriving files; 2,193 calls in 295 files; 36 with a string literal as the name | The majority; the class derives from the toolkit's `ObservableObject` and adds the method name |
| A copy of MVVM Light in `NINA.WPF.Base/Utility/MVVMLight` | 8 files; `GalaSoft` is used in 19 files | Copied source of a library that is no longer developed |
| `CommunityToolkit.Mvvm` | 176 `[ObservableProperty]` uses | What `AGENTS.md` asks for in new code |

Commands follow the same split: NINA's own `RelayCommand` and `AsyncCommand`, the MVVM Light `RelayCommand` and the toolkit's generated commands. The headless plan already moves command types that need `CommandManager` out of the headless assemblies, see [ui-seams](../../headless-core/03-target-design/ui-seams.md); that is the moment to end with one stack. Decision CD10 sets it: `CommunityToolkit.Mvvm` only, removing MVVM Light (`GalaSoft`) and NINA's handwritten `RelayCommand` and `AsyncCommand`, while keeping `BaseINPC` as a thin wrapper over `ObservableObject` and keeping `SerializableINPC` for the 7 data contract types with its `[Obsolete]` attribute removed.

## Compatibility paths for old versions

Eleven groups of paths exist for data or plugins from earlier versions. What version 4 does with each depends on the kind of data:

| Path | Location | Serves | In version 4 |
| --- | --- | --- | --- |
| Profile namespace rewrite with backup | `NINA.Profile/ProfileService.cs:418-454` | Profiles from before the module split | Becomes a migration step, see [user-data-migration](../../headless-core/03-target-design/user-data-migration.md) |
| Old flat device entries, image file types, rotator flag | `FlatDeviceSettings.cs:51`, `ImageFileSettings.cs:126`, `RotatorSettings.cs:69` | Old profiles | Migration steps |
| Dock layout fallbacks | `DockManagerVM.cs:347` and 3 tool view models | Layouts of 2.x | Migration steps |
| `Settings.Default.Upgrade()` | `NINA/App.xaml.cs:95` | Every update | Replaced by [settings-store](../../headless-core/03-target-design/settings-store.md) |
| Plugin copy from an earlier folder | `NINA.Plugin/PluginLoader.cs:278-320` | 2.x to 3.x | Removed; version 4 starts without plugins |
| Sequence type name fallback | `NINA.Sequencer/Serialization/JsonCreationConverter.cs:287-297` | Sequences from before the module split | Stays (HD11) |
| Map of plugin types merged into NINA | `SequenceItemCreationConverter.cs:68-75`, `PluginLoader.cs:778` | Sequences that used a merged plugin | Stays (HD11) |
| `DARKFLAT` read as `DARK` | `SequenceItemCreationConverter.cs:38-43` | Before 3.0 | Stays (HD11) |
| Entity upgraders | `JsonCreationConverter.cs:96-243` | Plugin-facing mechanism | Stays |
| The older sequencer | `SimpleSequenceVM.cs` with `CaptureSequenceList` | Its own file format | Stays as it is (CD12) |
| SQL migrations | 15 files in `NINA/Database/Migration` | Every database since the first | Stays; a new installation could start from a consolidated script |

The pattern for user data is the one decision HD8 already sets: a compatibility path that lives in runtime code becomes a step that transforms the stored file once.

## Older framework and Windows APIs

Seven uses have a current replacement:

- **`HttpWebRequest`**: `SkyGuardGuider.cs:451` and `:662`, `AstrometryIndexDownloaderVM.cs:610`
- **`DllImport`**: 98 declarations outside vendor SDK files and no `LibraryImport`; the headless plan touches every one in [platform-services-and-native-libraries](../../headless-core/03-target-design/platform-services-and-native-libraries.md)
- **WMI through `System.Management`**: `Logger.cs:97`, `SerialPortProvider.cs:42`, `QHYCamera.cs:1839`, `UsbDeviceWatcher.cs:71`
- **A command shell and Cygwin**: `LocalPlateSolver.cs:63-75` and `CLISolver.cs:149`
- **Late-bound COM**: `Dc3PinPointSolver.cs:62-175`
- **The `WebBrowser` control**: `BrowserBehavior.cs`, while WebView2 is already referenced
- **`GC.Collect`**: 4 calls; the one in `ImageControlVM.cs:658` goes with the image pipeline plan, the others are in the flat wizard and framing

Not found: `BinaryFormatter`, `Thread.Abort`, registry access.

## Dependencies with a successor or without a user

Package status is from memory and was not checked online. Use in source files was counted:

| Package | Version | Use | Remark |
| --- | --- | --- | --- |
| `Accord.Math` | 3.8.2-alpha | 25 files outside the fork use an Accord namespace | A pre-release of an archived project; the image pipeline plan removes the imaging fork and leaves the packages to this plan (CD14), see [accord-removal-stages](../../image-pipeline/04-target-design/accord-removal-stages.md) |
| `System.Data.SqlClient` | 4.9.1 | Referenced by 12 projects, used by no source file | Entity Framework 6 depends on it; the direct reference looks like a version pin and goes when the database layer changes |
| `Nito.Mvvm.Async` | 1.0.0-pre-04 | 2 files | A pre-release |
| `Nito.AsyncEx` | 5.1.2 | 27 files | Covers async locks and contexts that the rules in [async-and-threading-rules](../03-target-rules/async-and-threading-rules.md) reduce |
| `AsyncEnumerator` | 4.0.2 | 3 files | The language has `IAsyncEnumerable` |
| `Castle.Core` with `AsyncInterceptor` | 5.2.1, 2.1.0 | 1 file | A proxy generator for one use |
| `Microsoft.NETFramework.ReferenceAssemblies` | 1.0.3 | `NINA.Equipment` | A leftover of the .NET Framework time |
| Entity Framework 6 with `System.Data.SQLite`, MEF version 1 | | | Already tracked by the headless plan as spikes |

Vendored source: the Accord imaging fork (296 files), SOFA and NOVAS as native sources, `NINA.MGEN`, `nikoncswrapper`, the MVVM Light copy, and 7 vendor SDK wrapper files for the ToupTek-alike cameras.

## Code nothing uses

Six items are candidates for deletion; decision CD13 deletes the first 3. A name that occurs once in all tracked source is only its declaration:

- **`StarDataImport`**: a project that is in no solution, targets .NET 6 and has 9 files
- **`NINA.Sequencer/Logic/ValConverter.cs`**: excluded from the build at `NINA.Sequencer.csproj:30` and still tracked
- **`Accord - Backup.Imaging (NETStandard).csproj`**: a backup project file next to the real one
- **Types that occur once**: `AscomLogger`, `FloatRangeRule`, `GuideInfo`, `Hemisphere`, `SendCommandTypeEnum`, `ProgressFactory`, `MeridianCrossingAnnotationConverter` and 9 request classes in `PHD2Methods.cs`
- **Conditional code for platforms that do not exist here**: `SILVERLIGHT`, `NETFX_CORE`, `WINDOWS_UWP` and `PLATFORMNET45` in 7 vendor SDK files and 6 MVVM Light files
- **Excluded pages**: `NINA.csproj:420-422` removes 3 XAML pages from the build

Public types in a library can be plugin API. [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md) checked the list: published plugins reference `ProgressFactory`, `SendCommandTypeEnum` and the PHD2 method classes, so these 3 are not unused; no published plugin references `AscomLogger`, `FloatRangeRule`, `GuideInfo`, `Hemisphere` or `MeridianCrossingAnnotationConverter`. Orphaned XAML resources were not searched.

## Duplication and size

Three places repeat code, and the largest classes are drivers and view models:

- **ToupTek-alike vendor files**: 7 SDK files of 2,979 to 4,207 lines each and 7 `*SDKWrapper.cs` adapters of 220 to 237 lines each; `ToupTekAlikeCamera.cs` already holds the shared camera logic, while the adapters span 7 distinct vendor P/Invoke CLR type sets and SDK versions, so deduplication evaluates code generation or dynamic native bindings rather than a shared base class inside the core plugin (decision HD16)
- **Device choosers**: 11 chooser view models, each with its own enumeration method; the camera one has 296 lines, the filter wheel one 279
- **`CoreUtil`**: 42 public static members for paths, version, time, delays, dialogs, settings and file copies, with mutable public static fields (`CoreUtil.cs:31-36`); decision CD28 splits it into focused services

| Largest files, lines | | Longest methods, lines | |
| --- | ---: | --- | ---: |
| `QHYCamera.cs` | 2,042 | `FITSHeader.ExtractMetaData` | 353 |
| `FramingAssistantVM.cs` | 1,765 | `ColorSchema.ReadColorSchemas` | 352 |
| `FLICamera.cs` | 1,524 | `XISFHeader.Populate` | 299 |
| `PHD2Guider.cs` | 1,326 | `CameraChooserVM.GetEquipment` | 296 |
| `SymbolBroker.cs` | 1,311 | `QHYCamera.ConnectSync` | 289 |
| `SkyAtlasVM.cs` | 1,293 | `IoCBindings.Load` | 261 |
| `TelescopeVM.cs` | 1,172 | `Expression.Evaluate` | 235 |

Method lengths are estimates from indentation.

## What the comments say

The code does not document its debt: 9 `TODO` comments exist outside tests, and no `FIXME` or `HACK`. Debt is found by reading, not by searching for markers.

## What was not verified

- **Package status**: maintenance state of each package, online
- **Callers of obsolete members**: counted for the command types only
- **XAML**: unused views, resources and dictionary keys
- **Plugin use**: whether a plugin uses a type that the repository does not
