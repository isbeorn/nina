---
title: Where WPF types are stored in user data and exposed to plugins
tags:
  - current-state
  - persistence
  - contracts
area: current-state
status: active
contentType: Reference
---

# Where WPF types are stored in user data and exposed to plugins

Two kinds of WPF use outlive a refactoring: types whose serialized form is in user files, and types in signatures that plugins compile against. Version 4 may change both, except for type names in sequence files (decision HD11). The first kind needs a migration step and the second an entry in the guide for plugin authors. This note lists every case found.

## WPF types in stored user data

Profiles are written with the data contract serializer as XML (`NINA.Profile/Profile.cs`). Three places store a WPF `Color`:

| Stored member | Declared in | Stored form |
| --- | --- | --- |
| 16 colors per color schema | `NINA.Core/Utility/ColorSchema/ColorSchema.cs:418-591` | The WPF struct's members |
| `GuideChartRightAscensionColor`, `GuideChartDeclinationColor` | `NINA.Profile/GuiderSettings.cs:628,640` | The WPF struct's members |
| Plugin colors through `IPluginSettings` | `NINA.Profile/PluginSettingsTemplate.cs` | An integer in ARGB order |

A profile from a 3.x installation shows the stored form of the first two. The element names its XML namespace after the WPF assembly, and it holds 8 values:

```xml
<GuideChartDeclinationColor
    xmlns:a="http://schemas.datacontract.org/2004/07/System.Windows.Media">
  <a:A>255</a:A><a:B>0</a:B><a:G>0</a:G><a:R>255</a:R>
  <a:ScA>1</a:ScA><a:ScB>0</a:ScB><a:ScG>0</a:ScG><a:ScR>1</a:ScR>
</GuideChartDeclinationColor>
```

Two facts make this readable without WPF. The 4 byte values `A`, `R`, `G` and `B` hold the full color, and the element is plain XML. A migration step can read it as text and write a neutral value.

The profile format also contains CLR namespaces as XML namespaces, such as `http://schemas.datacontract.org/2004/07/NINA.Profile`. An earlier restructuring already had to rewrite them (`NINA.Profile/ProfileService.cs:420-428`).

The foundation libraries store no other WPF type. The application settings of the host store 4 WPF font types: `ApplicationFontFamily`, `FontStretch`, `FontStyle` and `FontWeight` (`NINA/Properties/Settings.settings:17-30`), which `H1` migrates.

## Type names in sequence files

Sequence files store CLR type names with an assembly name, because the serializer runs with `TypeNameHandling.All` (`NINA.Sequencer/Serialization/SequenceJsonConverter.cs:46`).

The reader maps the old application assembly name to `NINA.Sequencer` (`NINA.Sequencer/Serialization/JsonCreationConverter.cs:287-290`). Plugin entities are stored with the plugin's assembly name. A plugin can supply an `ISequenceEntityUpgrader` to convert its own stored entities.

Files therefore depend on 3 names per entity: namespace, type name and assembly name. Version 4 keeps all 3, because 3.x and version 4 share the files (decision HD11).

## Application settings

Application-scoped values are stored through `Properties.Settings`, in a `user.config` file whose folder name is derived from the path of the executable. The host has 15 such values (`NINA/Properties/Settings.Designer.cs`), used at 57 places in 9 files.

One development PC shows the effect of the path-derived location: 18 `NINA.exe_Url_*` folders and 26 `NINA_Url_*` or `NINA_Path_*` folders under the application data folder. Each is a separate settings location.

The host has code to recover from a damaged settings file and to upgrade values after a version change (`NINA/App.xaml.cs:93-98`). Plugins store their own application-scoped values the same way and save them through `CoreUtil.SaveSettings(ApplicationSettingsBase)` (`NINA.Core/Utility/CoreUtil.cs:311`). Decision HD9 replaces this mechanism, see [settings-store](../03-target-design/settings-store.md).

## WPF and GDI+ types in plugin-facing signatures

These public members use a WPF or `System.Drawing` type. Version 4 changes each of them:

| Member | Type | Declared in |
| --- | --- | --- |
| `ISequenceEntity.Icon` | `GeometryGroup` | `NINA.Sequencer/Interfaces/ISequenceEntity.cs:31` |
| `IDockableVM.ImageGeometry` | `GeometryGroup` | `NINA.Equipment/Interfaces/ViewModel/IDockableVM.cs:25` |
| `ISequencerFactory` views, 4 properties | `ICollectionView` | `NINA.Sequencer/Interfaces/ISequencerFactory.cs:31-34` |
| `Expression.InfoButtonColor` | `SolidColorBrush` | `NINA.Sequencer/Logic/Expression.cs:306` |
| `IImageControlVM.Image`, `IImagingMediator.SetImage`, `IImagingVM.SetImage` | `BitmapSource` | `NINA.Equipment/Interfaces` |
| `ImageSavedEventArgs.Image` | `BitmapSource` | `NINA.WPF.Base/Interfaces/Mediator/IImageSaveMediator.cs:96` |
| `ISkySurvey.Image`, `ISkyMapAnnotator.SkyMapOverlay` | `BitmapSource`, `ImageSource` | `NINA.WPF.Base/SkySurvey` |
| `PlateSolveProgress.Thumbnail`, `PlateSolvingStatusVM.Thumbnail` | `BitmapSource` | `NINA.PlateSolving`, `NINA.WPF.Base` |
| `IDeepSkyObject.Image`, `SkyObjectBase.Image` | `BitmapSource` | `NINA.Astrometry` |
| `Coordinates.XYProjection`, `ViewportFoV`, `WorldCoordinateSystem.Point` | `Point`, `Vector` | `NINA.Astrometry` |
| `AstroUtil.Polar3DToCartesian` | `Vector3D` | `NINA.Astrometry/AstroUtil.cs:935` |
| `IGuiderSettings` chart colors, `IPluginSettings` color accessors, `ColorSchema` | `Color` | `NINA.Profile`, `NINA.Core` |
| `IMyMessageBoxVM.Show` | `MessageBoxResult`, `MessageBoxButton` | `NINA.Core/Interfaces/IMyMessageBoxVM.cs:21` |
| `IWindowService.Show` and `ShowDialog` | `ResizeMode`, `WindowStyle` | `NINA.Core/Utility/WindowService/WindowService.cs` |
| `IImageGeometryProvider.GetImageGeometry` | `GeometryGroup` | `NINA.Core/Model/IImageGeometryProvider.cs:21` |
| `IMGEN.ReadDisplay`, `LEDState` | `System.Drawing.Bitmap`, `Color` | `NINA.MGEN` |
| ASI and SBIG wrapper methods | `System.Drawing.Size`, `Point` | `NINA.Equipment/SDK` |

The image contracts in `NINA.Image` are not repeated here. The image pipeline vault lists them in `02-current-state/plugin-facing-contracts.md`.

## What this means for the plan

The two lists feed two deliverables:

- **Migration steps**: color values in profiles and WPF font values in application settings, designed in [user-data-migration](../03-target-design/user-data-migration.md); type names in sequence files stay as they are (decision HD11)
- **Guide entries**: one entry per row of the signature table, collected in [what-changes-for-plugin-authors](../03-target-design/what-changes-for-plugin-authors.md)
