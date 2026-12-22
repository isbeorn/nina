---
title: What NINA.WPF.Base contains and which parts are not UI
tags:
  - current-state
  - inventory
  - wpf-base
  - view-models
area: current-state
status: active
contentType: Reference
---

# What NINA.WPF.Base contains and which parts are not UI

`NINA.WPF.Base` holds two different things in one assembly: an application layer of mediators, view models and numerical code, and a WPF layer of views, resources and behaviors. The sequencer and the plugin loader need the first and receive the second with it. This note sorts the 150 C# files and 37 XAML files into the two groups.

## Content by folder

The folders divide into logic, WPF and a mixed group:

| Folder | Files | Kind |
| --- | ---: | --- |
| `Mediator` | 16 | Logic: mediator implementations |
| `Interfaces/Mediator`, `Interfaces/ViewModel`, `Interfaces` | 27 | Logic: 3 mediator interfaces, 21 view-model interfaces, 3 others |
| `ViewModel/Equipment` | 30 | Logic: device view models, chooser view models, `DomeFollower` |
| `ViewModel/AutoFocus`, `ViewModel` | 11 | Logic: autofocus, meridian flip, plate solving status, `BaseVM`, `DockableVM` |
| `Utility/AutoFocus` | 7 | Logic: curve fitting with Accord and OxyPlot core types |
| `SkySurvey` | 20 | Mixed: survey download and caching, with `BitmapSource` throughout |
| `Model/Equipment/.../Simulator` | 9 | Mixed: simulator camera and safety monitor plus 2 settings views |
| `Utility/MVVMLight` | 8 | Logic: a forked `RelayCommand` and weak actions |
| `Behaviors`, `View`, `InputBox` | 14 | WPF |
| `Resources` | 29 XAML | WPF: styles, templates, icon geometry |

Mediator interfaces for devices are not here. They are in `NINA.Equipment/Interfaces/Mediator`; their implementations are in this assembly.

## What the logic classes take from WPF

The logic group is not clean. These uses reach beyond `ICommand`:

| WPF use | Files | Examples |
| --- | ---: | --- |
| `Application.Current` | 17 | `DockableVM.cs:37` reads an icon geometry; device view models; `ProgressFactory` |
| Dispatcher | 8 | `GuiderVM`, `TelescopeVM`, sky survey classes |
| `BitmapSource` or `ImageSource` | 17 | All of `SkySurvey`, `SimulatorCamera`, `PlateSolvingStatusVM`, `ImagingMediator` |
| `MyMessageBox` | 9 | Device view models |
| `IWindowService` | 7 | Dialogs opened from view models |
| `System.Drawing` | 6 | Geometry types |

OxyPlot core types (`DataPoint`, `ScatterErrorPoint`) appear in 14 files, including the public `IAutoFocusVM`. OxyPlot core is a platform-neutral package; only `View/CachedPlot.cs` uses the WPF plot control.

## What the sequencer takes from this assembly

`NINA.Sequencer` uses 12 types from `NINA.WPF.Base` in its C# code, in 30 files. None of them is a view:

- **Mediator interfaces**: `IImageSaveMediator` (22 uses), `IApplicationStatusMediator` (10), `IApplicationMediator` (4)
- **View-model interfaces**: `IImageHistoryVM` (27 uses), `IFramingAssistantVM` (2)
- **Factories**: `IAutoFocusVMFactory` (14), `IMeridianFlipVMFactory` (3)
- **Classes**: `PlateSolvingStatusVM` (8), `DockableVM`, `DataTemplatePostfix`

Sequencer XAML uses controls and resources from `NINA.CustomControlLibrary` (26 namespace references) and from `NINA.WPF.Base` (22). Sequencer C# code uses nothing from `NINA.CustomControlLibrary`.

So the sequencing engine needs the application layer and not the WPF layer. The single assembly is the only reason for the reference to WPF.

## Packages

Ten NuGet packages and the `Accord.Imaging` project (`Accord.Imaging/Accord.Imaging (NETStandard).csproj`, retired in image pipeline milestone `M7`) are referenced, and they divide the same way:

| Package | Used by | Group |
| --- | --- | --- |
| `CsvHelper` | `Model/ImageHistoryPoint.cs` | Logic |
| `Nito.Mvvm.Async` | Device view models, `IAnchorable*VM` interfaces | Logic |
| `OxyPlot.Contrib`, `OxyPlot.Contrib.Wpf`, `OxyPlot.Wpf` | `View/CachedPlot.cs`, `View/AltitudeChart.xaml` | WPF |
| `Microsoft.Web.WebView2` | `View/Browser.xaml.cs` | WPF, Windows only |
| `Microsoft.Xaml.Behaviors.Wpf` | Behaviors and styles | WPF |
| `DotNetProjects.Extended.Wpf.Toolkit` | 2 XAML styles | WPF |
| `AsyncEnumerator` | Live view in `ViewModel/Equipment/Camera/CameraVM.cs` | Logic |
| `System.Data.SqlClient` | No use found | Candidate for removal |

## Public members with WPF types

These plugin-facing members of the application layer use a WPF type:

- **`ImageSavedEventArgs.Image`**: `BitmapSource` (`Interfaces/Mediator/IImageSaveMediator.cs:96`), retired by the image pipeline plan
- **`IImagingMediator.SetImage`**: `BitmapSource`, declared in `NINA.Equipment`
- **`ISkySurvey.Image`** and **`ISkyMapAnnotator.SkyMapOverlay`**: `BitmapSource` and `ImageSource`
- **`PlateSolvingStatusVM.Thumbnail`**: `BitmapSource`
- **`DockableVM.imageGeometry`**: a protected `GeometryGroup` field that plugin dockables inherit

## What this means for the plan

Three conclusions shape [h5-application-layer](../04-milestones/h5-application-layer.md):

- **The split line is visible in the folders**: about 100 files are logic, 14 C# files and the 29 resource files are WPF, and 29 files are mixed
- **Sky survey is the largest mixed area**: 20 files that download, cache and draw
- **Device choosers bind the layer to vendor drivers**: see [equipment-and-solver-inventory](equipment-and-solver-inventory.md)
