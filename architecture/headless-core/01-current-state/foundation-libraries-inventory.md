---
title: What ties NINA.Core, NINA.Profile and NINA.Astrometry to Windows
tags:
  - current-state
  - inventory
  - foundation
area: current-state
status: active
contentType: Reference
---

# What ties NINA.Core, NINA.Profile and NINA.Astrometry to Windows

The three foundation libraries hold 146 files that import `System.Windows`. About 120 of them are UI-only types that can move out unchanged. The rest is a short list: commands tied to the WPF command manager, collections tied to the dispatcher, colors and points in settings and math, images on sky objects and 4 operating-system services. The classes are defined in [windows-dependency-classes](windows-dependency-classes.md).

## NINA.Core: UI-only types

`NINA.Core` contains a view layer that other projects and plugins use from XAML. These folders are class A in full:

| Folder | Files | Content |
| --- | ---: | --- |
| `Utility/Converters` | 76 | Value converters, including OxyPlot axis converters |
| `Utility/ValidationRules` | 18 | WPF validation rules |
| `Utility/Notification` | 11 | Toast notifications and `NotificationHostWindow.xaml` |
| `MyMessageBox` | 4 | Message box view model and `MyMessageBoxView.xaml` |
| `Utility/WindowService` | 3 | `CustomWindow`, `WindowService` and its factory |

Eleven more files in `Utility` are UI-only: `BindingProxy`, `DataPipes`, `DeferredContent`, `DialogCloser`, `ButtonHelper`, `TabControlEx`, `EnumBindingSourceExtension`, `ValidationRules`, `Extensions/WPFExtensions`, the `LocExtension` class in `Locale/Loc.cs:57` and the `ThemeInfo` attribute in `Properties/AssemblyInfo.cs:43`.

## NINA.Core: logic entangled with WPF

Seven places in `NINA.Core` mix headless logic with a WPF type:

| File | WPF use | Who depends on it |
| --- | --- | --- |
| `Utility/AsyncCommand.cs:36-41,120` | `CommandManager.RequerySuggested`, `Application.Current.Dispatcher` | Every view model that creates an `AsyncCommand` |
| `Utility/RelayCommand.cs:81-86` | `CommandManager.RequerySuggested` | Every view model that creates a `RelayCommand` |
| `Utility/AsyncObservableCollection.cs:29-30` | `DispatcherSynchronizationContext` from `Application.Current.Dispatcher` | Lists that worker threads fill |
| `Utility/ObservableLimitedSizeStack.cs:30-31` | Same | History stacks |
| `Utility/ApplicationResourceDictionary.cs:21` | `Application.Current.Resources[key]` | Icon lookup for sequence entities and dockables |
| `Utility/Http/HttpDownloadImageRequest.cs:26-51` | Returns `BitmapSource` | Sky survey and planetary image downloads |
| `Utility/ColorSchema/ColorSchema.cs:395` | 16 `System.Windows.Media.Color` properties | Profile persistence, see [persisted-and-public-wpf-types](persisted-and-public-wpf-types.md) |

`CoreUtil.cs:300` returns a WPF `OpenFileDialog`, and `IMyMessageBoxVM` uses `MessageBoxResult` and `MessageBoxButton`.

## NINA.Core: operating-system services

Four services are Windows-only, and each has one feature behind it:

- **Native library loading**: `Utility/DllLoader.cs:24-29` calls `kernel32` `LoadLibrary` and `SetDllDirectory`. 35 call sites in 5 projects load native libraries through it
- **Serial port discovery**: `Utility/SerialCommunication/SerialPortProvider.cs:42,91` queries WMI class `Win32_PnPEntity` to find and describe COM ports
- **System information**: `Utility/Logger.cs:97` queries WMI for installed memory to write the log header
- **Process start with another token**: `Utility/InvokeProcess.cs:83-92` calls `advapi32` and `kernel32`; its sole caller is `NINA/ViewModel/VersionCheckVM.cs:109`

Two more are window-related and leave with the UI-only types: monitor metrics through `user32` (`Utility/Extensions/WPFExtensions.cs:30-41`) and display-change events for notifications.

## NINA.Core: packages

Eighteen packages are referenced; the table lists the platform-sensitive, notable and unused ones:

| Package | Used in | Status off Windows |
| --- | --- | --- |
| `System.Management` | `Logger.cs`, `SerialPortProvider.cs` | Windows only |
| `System.Data.SQLite`, `System.Data.SQLite.EF6` | `Database/NINADbContext.cs:22-23` | Decided: replaced by `Microsoft.Data.Sqlite` (decision HD29) |
| `SourceGear.sqlite3` | Transitive SQLite native dependency; no direct use found | Removed with SQLite switch (decision HD29) |
| `System.IO.Ports` | `Utility/SerialCommunication` | Works on Linux with different port names |
| `Accord.Math` | Numerical utilities | Removed and replaced (decision CD14) |
| `CommunityToolkit.Mvvm` | MVVM source generators (`[ObservableProperty]`, `[RelayCommand]`) | Portable; replaces MVVM Light and handwritten commands (decision CD10) |
| `System.Runtime.Caching` | `Utility/MicroCache.cs` | Portable on `net10.0` |
| `System.ComponentModel.Composition` | Required by `NINA.Sequencer` and `NINA.Plugin` for MEF discovery | Portable; not a removal candidate |
| `System.Data.SqlClient` | No use found in this project | Candidate for removal |

`Properties/Settings.settings` uses `System.Configuration`; decision HD9 replaces it with the headless settings store in [settings-store](../03-target-design/settings-store.md).

## NINA.Profile

`NINA.Profile` has 4 files with real WPF use and no UI-only type:

- **Dispatcher calls**: `ProfileService.cs` calls `Application.Current.Dispatcher` at 10 places and writes the active profile into `Application.Current.Resources` (`ProfileService.cs:320`)
- **Window activation**: `ProfileService.ActivateInstanceWatcher` takes a WPF `Window` and uses named `EventWaitHandle` objects to signal a running instance (`ProfileService.cs:466-493`)
- **Colors in settings**: `IGuiderSettings` has 2 `Color` properties (`NINA.Profile/Interfaces/IGuiderSettings.cs:60-61`), persisted in the profile
- **Colors for plugins**: `IPluginSettings.GetValueColor` and `SetValueColor` take a WPF `Color` and store it as an integer

Default folders come from `Environment.SpecialFolder` values. The API exists on every platform; the resulting paths differ.

## NINA.Astrometry

`NINA.Astrometry` has 6 converters and 9 files where math and models use WPF value types:

| File | WPF type | Use |
| --- | --- | --- |
| `Coordinates.cs:405,426` | `System.Windows.Point` | Result of `XYProjection`, public |
| `ViewportFoV.cs:27,58` | `Point`, `Vector` | Viewport center and shift, public |
| `WorldCoordinateSystem.cs:137` | `Point` | Reference pixel, public |
| `AstroUtil.cs:935` | `Vector3D` | Result of `Polar3DToCartesian`, public |
| `SkyObjectBase.cs:238`, `Interfaces/IDeepSkyObject.cs:33` | `BitmapSource` | Preview image of a sky object, public |
| `DeepSkyObject.cs`, `DatabaseInteraction.cs:426-430` | `Func<SkyObjectBase, Task<BitmapSource>>` | Image factory |
| `MoonInfo.cs:92` | `Color` | Display color of the moon phase |

`MoonPhaseToGeometryConverter` reads geometry resources from `Application.Current.Resources`.

The library loads 2 native libraries through `DllLoader`: SOFA (`SOFA.cs:27-30`, 18 declarations) and NOVAS (`NOVAS.cs:26-44`, 13 declarations). Both exist as Windows x64 binaries under `NINA/External/x64`. NOVAS also reads the ephemeris file from `External/JPLEPH`.

## What this means for the plan

The foundation is the smallest technical problem and the widest in reach. Three properties shape [h2-foundation-libraries](../04-milestones/h2-foundation-libraries.md):

- **Most files move, few change**: about 120 UI-only files leave for the Windows layer with their namespaces unchanged
- **Core seams unlock everything above**: UI-thread marshaling, file dialogs and resource lookup are used by every other project, while handwritten commands move to `CommunityToolkit.Mvvm` (decision CD10)
- **Two value types need care**: `Color` is persisted and `Point` is public math API
