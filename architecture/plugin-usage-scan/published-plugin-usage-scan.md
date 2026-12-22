---
title: What the published plugins use from the NINA assemblies
tags:
  - plugins
  - scan
  - version-4
area: plugin-usage
status: active
contentType: Reference
---

# What the published plugins use from the NINA assemblies

A metadata scan of the 127 published plugins that target 3.x shows which types and members of the NINA assemblies they reference. Every type and member name resolves against the current nightly; 12 references in 6 plugins name a signature that the nightly no longer has. For version 4 the widest change is splitting `CoreUtil` at 78 plugins (decision CD28), followed by obsolete member removals at 65 plugins and the image contract removal list at 63 plugins. Mediator methods that return a failure value reach 55 plugins and revised MVVM removals reach 35 plugins (37 including `RelayCommandExtensions`) because decision CD10 keeps `BaseINPC`. The vendor driver move reaches 4. This page states the numbers per plan. The full data is in 3 files next to this note.

## What was scanned and how

The scan read assembly metadata and ran no plugin code.

- **Input**: the public manifest repository `nina.plugin.manifests` at commit `2ed38c8` of 2026-12-17, which lists 129 plugins in 512 manifest files
- **Selection**: the latest version of each plugin whose minimum application version is 3.x: 127 plugins, 8 of them on the beta channel
- **Download**: 127 packages, 663 MB, on 2026-12-20; every package matched the SHA256 checksum in its manifest
- **Reading**: each package was opened as a zip stream or as a single file, and every managed file in it was read with `System.Reflection.Metadata`; nothing was extracted to disk, loaded or run
- **What a row is**: a type reference, a member reference with its decoded signature, a base class or an implemented interface, for each file that references a NINA assembly
- **Reference build**: 3.3.0.1074 from commit `d85f0ca44`; a reference is flagged when its type or member is missing in that build, when no member with the same signature exists, or when the member has an `[Obsolete]` attribute

The tool is 4 files in `plugin-usage-scan/tool`: `Program.cs` with its project file reads the metadata, `XamlScan.cs` reads the compiled XAML, and `download.ps1` fetches the packages one at a time. Build it from a copy outside the repository, so that the build properties of the repository root do not apply to it. Roadmap entry P22 in [v3-prework](../roadmap/v3-prework.md) turns it into a repeatable step.

## What the packages look like

Five facts describe the packages:

- **Target framework**: 110 plugins target .NET 8, 15 target .NET 10, 2 target .NET 7 and 1 has no framework attribute (sum 128 across 127 plugins because `CPU\GPU Computing for NINA` ships assemblies targeting both .NET 8 and .NET 10)
- **Compiled against**: 35 plugins reference `NINA.Plugin` 3.0, 19 reference 3.1, 59 reference 3.2 and 15 reference 3.3; one plugin has assemblies on 2 of these
- **Shape**: 108 packages are archives and 19 are a single file; 4 plugins have more than one assembly of their own; 15 packages contain native files
- **WPF**: all 127 plugins reference `PresentationFramework`, so no published plugin is free of WPF today; decision HD13 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md) keeps the separate UI assembly optional
- **Copies of host assemblies**: 3 packages (AI Assistant, AstroManager, Touch 'N' Stars) ship their own copies of 11 NINA assemblies and of the 5 Accord assemblies

The plugins use 675 types and 3,102 members of the NINA assemblies (normalized case-insensitively across assembly names, merging `NINA.PlateSolving` and `NINA.Platesolving`, which would otherwise double-count 7 types and 23 members):

| Assembly | Types used | Members used | Plugins |
| --- | ---: | ---: | ---: |
| `NINA.Plugin` | 16 | 50 | 127 |
| `NINA.Core` | 106 | 262 | 125 |
| `NINA.Profile` | 43 | 419 | 125 |
| `NINA.WPF.Base` | 76 | 288 | 116 |
| `NINA.Equipment` | 126 | 634 | 111 |
| `NINA.Sequencer` | 170 | 715 | 84 |
| `NINA.Astrometry` | 51 | 296 | 81 |
| `NINA.Image` | 69 | 380 | 77 |
| `NINA.PlateSolving` | 15 | 56 | 36 |
| `NINA.CustomControlLibrary` | 1 | 0 | 2 |
| `NINA.Sequencer.Generators` | 2 | 2 | 2 |

The plugin counts in the table include assembly references with no member rows (`asmref`-only references); 5 assemblies therefore report 1 more plugin than a distinct-plugin filter on `plugin-references.tsv`.

## References the current nightly does not satisfy

Six plugins call a member with a signature that build 3.3.0.1074 does not have. The name exists, so the plugin loads, and the call fails when it runs. All 12 references are to members that changed during the 3.x line; none is a version 4 change.

| Plugin and version | Member | What differs |
| --- | --- | --- |
| Mode Debutant 0.9.2.0 | Constructors of `DeepSkyObjectContainer`, `SmartExposure`, `MeridianFlipTrigger`, `CenterAfterDriftTrigger` | Parameter lists |
| Observatory Planner 1.2.0.0 | Constructors of `DeepSkyObjectContainer`, `MeridianFlipTrigger`, `DitherAfterExposures`, `AutofocusAfterFilterChange` | Parameter lists |
| Multi-Filter Sky Flats 0.1.22.0 | Constructor of `SkyFlat` | Parameter list |
| ExoPlanets 2.2.1.0 | `BasicBody.Calculate` | The plugin expects a `Task`; the method returns `void` |
| Alpaca 1.0.2.0 | `IWritableSwitch.SetValue` | The plugin expects a method without parameters |
| Orbitals 3.3.0.5 | `SkyMapAnnotator.SkyMapOverlay` | The plugin expects `BitmapSource`; the property on the concrete class is `ImageSource` |

Nine of the 12 are constructors of built-in sequence entities (4 in Mode Debutant, 4 in Observatory Planner and 1 in Multi-Filter Sky Flats). A plugin that creates a built-in instruction with `new` breaks whenever that instruction gets a new dependency. That is an argument for the factory as the only supported way to create one.

## Image pipeline contracts

Sixty-three plugins use at least one member on the removal list in [plugin-compatibility-rules](../image-pipeline/04-target-design/plugin-compatibility-rules.md), and 51 subscribe to at least one image event.

| Member on the removal list | Plugins |
| --- | ---: |
| `IRenderedImage`, any reference | 44 |
| `ImageSavedEventArgs.Image` | 19 |
| `IImagingMediator.PrepareImage` | 21 |
| `IImageData.RenderBitmapSource` or `RenderImage` | 18 |
| `IImageArray.FlatArray` | 15 |
| `IImageSaveMediator.Enqueue` | 14 |
| `IDebayeredImage`, any reference | 12 |
| `ImagePreparedEventArgs.RenderedImage` | 9 |
| `ImageUtility` methods with `Bitmap` or `BitmapSource` | 8 |
| `BeforeFinalizeImageSavedEventArgs.Image` | 7 |
| `MatchStarPositions`, `DetectedStar.Position`, `BrightestStarPositions` | 7 |
| `IStarDetection`, referenced | 7 |
| `IStarDetection`, implemented | 4 |
| `NoBlurCannyEdgeDetector` | 4 |
| `IImagingMediator.SetImage` | 4 |
| `StarDetection` class of NINA v1 | 3 |
| `IStarAnnotator`, referenced | 3 |
| `IImageControlVM.Image` | 2 |
| `ColorRemappingGeneral`, `BayerFilter16bpp` | 2 each |
| `IStarAnnotator`, implemented | 1 |

The 4 detector plugins are ExoPlanets, Hocus Focus, RGB HFR Analyzer and SpeckleInterferometry. Hocus Focus is the one annotator.

Event subscriptions, by event:

| Event | Plugins |
| --- | ---: |
| `ImageSaved` | 30 |
| `BeforeFinalizeImageSaved` | 19 |
| `ImagePrepared` | 11 |
| `BeforeImageSaved` | 10 |

Decision CD26 in [code-health-decision-log](../code-health/02-decisions/code-health-decision-log.md) moves these callbacks to a background thread, so it concerns the same 51 plugins.

### Accord references

Fifteen plugins reference Accord types in their own code. The scan of the development PC in [plugin-facing-contracts](../image-pipeline/02-current-state/plugin-facing-contracts.md) had found 4.

| Accord assembly | Plugins | Which |
| --- | ---: | --- |
| `Accord.Imaging` | 5 | Benchmark, CPU\GPU Computing for NINA, ExoPlanets, Hocus Focus, SpeckleInterferometry |
| `Accord` (`Point`, `IntPoint` and others) | 10 | Advanced API, Astral Warden Beacon, CPU\GPU Computing for NINA, ExoPlanets, Hocus Focus, Livestack, Manual Focuser, Pentax Camera and Focuser Driver, SpeckleInterferometry, Three Point Polar Alignment |
| `Accord.Math` | 6 | ExoPlanets, Hocus Focus, LumixCamera, Powerups Migration Bridge, SpeckleInterferometry, Three Point Polar Alignment |
| `Accord.Statistics` | 4 | 10 Micron Tools, ASA Tools, ExoPlanets, Hocus Focus |

Eight plugins reference `Accord.Point`, 7 of them through the star position members of NINA. The 8 plugins that use `Accord.Math` or `Accord.Statistics` rely on NINA shipping those packages; decision CD14 removes them, so these plugins have to ship their own copy.

## Headless core

Sixty-one members of the assemblies inside the headless boundary have a WPF, GDI+ or Accord type in their signature and are used by plugins; 70 plugins use at least one.

| Member group | Type in the signature | Plugins |
| --- | --- | ---: |
| `Icon` on sequence items, triggers and conditions | `GeometryGroup` | 29 |
| `IRenderedImage.Image` | `BitmapSource` | 28 |
| `MyMessageBox.Show` | `MessageBoxResult`, `MessageBoxButton` | 16 |
| `IWindowService.Show` and `ShowDialog` | `ResizeMode`, `WindowStyle` | 18 |
| `DetectedStar.Position` and `BoundingBox` | `Accord.Point`, `System.Drawing.Rectangle` | 8 |
| `ImageUtility` conversions | `Bitmap`, `BitmapSource` | 8 |
| `Coordinates.XYProjection` | `System.Windows.Point` | 4 |
| `ColorSchema` colors, `IPluginOptionsAccessor.GetValueColor` | `Color` | 6 |

Three more facts concern the headless milestones:

- **`NINA.WPF.Base` is used by 116 plugins**: `DockableVM` (64), `IImageSaveMediator` (61), `IOptionsVM` (39), `IImageHistoryVM` (32), `IApplicationStatusMediator` (31), `BaseVM` (28), `IFramingAssistantVM` (23); milestone `H5` moves this logic to `NINA.Application`, so these references change their assembly
- **`CoreUtil` is used by 78 plugins**: `SaveSettings` (61), `APPLICATIONTEMPPATH` (19), `Wait` (16), `Version` (12); decision CD28 and roadmap entry V19 divide the class
- **`Properties.Settings`**: 76 plugins have their own settings class on `ApplicationSettingsBase`, and 76 use `IPluginOptionsAccessor`; the import helper of decision HD9 matters to the first group

### Vendor classes

Four plugins reference a class that the driver prework moves out of `NINA.Equipment`. This answers the point listed as not known in [core-driver-plugins-in-3x](../headless-core/04-milestones/core-driver-plugins-in-3x.md).

| Plugin | Vendor type referenced |
| --- | --- |
| Lens AF | `EDCamera`, `NikonCamera`, 4 types of `EDSDKLib` |
| ASA Tools | Types of `EDSDKLib` |
| InfluxDB Exporter | `QHYCamera` |
| SkyFlats | `DriverUranusReport` of the Pegasus Astro Unity types |

No plugin references a type in a `NINA.Equipment.SDK` namespace. Other concrete device classes that plugins reference stay in the headless package: `DirectGuider` (2), `PersistSettingsCameraDecorator` (2), `ManualRotator` (1), `DummySwitch` (1) and the PHD2 classes (3).

## Device contracts and failure handling

Fifteen plugins implement a device, 38 consume device state and 55 call a mediator method that reports failure through its return value.

| What a plugin does | Plugins | Decision that changes it |
| --- | ---: | --- |
| Implements `IEquipmentProvider` | 15 | CD23, CD24 |
| Implements `ICamera` | 8 | CD23 |
| Implements `IFocuser` | 6 | CD23 |
| Implements another device interface | 6 | CD23 |
| Implements a device consumer interface | 38 | CD26 |
| Calls a mediator method that returns `bool` or `Task<bool>` | 55 | CD16 |
| Calls a member of a device interface directly, `IDevice` included | 20 | CD23 |
| Uses the static `Notification` class | 81 | None; CD17 is a rule for NINA's own operations |
| References `SequenceEntityFailedException` | 32 | None; the type stays |
| Reads or sets the error behavior of an entity | 8 | CD20 |

The 31 mediator methods with a failure value that plugins call, by plugins: `SlewToCoordinatesAsync` (24), `SetTrackingEnabled` (19), `StopGuiding` (18), `StartGuiding` (17), `UnparkTelescope` (16), `ParkTelescope` (13), `SetTrackingMode` (12), `FindHome` (10), `Sync` (9), `CoolCamera` (9), `SlewToAzimuth` on the dome (7), `Dither` (6). A plugin that ignores the returned value today gets an exception after decision CD16, so this is the change with the least visible effect at compile time.

The most used mediators are `ICameraMediator` (71 plugins), `ITelescopeMediator` (62), `IImageSaveMediator` (61), `IFilterWheelMediator` (55), `IImagingMediator` (51), `IGuiderMediator` (45) and `IFocuserMediator` (44).

## Code health

Because revised decision CD10 keeps `BaseINPC` (as a thin wrapper over `ObservableObject`) and `SerializableINPC`, the MVVM removal affects 35 plugins (37 including `RelayCommandExtensions`), down from 102 plugins when `BaseINPC` was scheduled for removal. The wider version 4 breaks are now `CoreUtil` at 78 plugins (decision CD28), obsolete member removals at 65 plugins (decision CD11) and the image pipeline removal list at 63 plugins.

| Type or member | Plugins |
| --- | ---: |
| `RaisePropertyChanged` or `RaiseAllPropertiesChanged` (preserved by revised CD10) | 96 |
| Inherits `BaseINPC` directly (preserved by revised CD10) | 53 |
| Inherits `DockableVM` or `BaseVM`, which derive from `BaseINPC` (preserved by revised CD10) | 64 |
| `RelayCommand` of `NINA.Core` | 19 |
| `AsyncCommand` of `NINA.Core` | 16 |
| `IAsyncCommand` | 10 |
| MVVM Light types from the copy in `NINA.WPF.Base` | 12 |
| References `CommunityToolkit.Mvvm` already | 76 |

Sixty-five plugins use at least one of 35 members or types that the build marks as obsolete, matched by exact signature. Decision CD11 removes them.

| Obsolete member or type | Plugins |
| --- | ---: |
| `RelayCommand`, `AsyncCommand` and `IAsyncCommand` of `NINA.Core` | See the table above |
| `RawConverterEnum` | 18 |
| `IImageDataFactory.CreateFromFile`, obsolete overload | 12 |
| `ISequenceHasChanged` | 12 |
| `ICameraSettings.RawConverter` | 9 |
| `AstroUtil.GetMoonPosition`, obsolete overload | 8 |
| `IExposureDataFactory.CreateRAWExposureData`, obsolete overload | 6 |
| `IApplicationSettings.SkyAtlasImageRepository` | 5 |
| `TopocentricCoordinates` constructor, obsolete overload | 5 |
| `ITelescopeMediator.SlewToCoordinatesAsync`, `ISwitchMediator.SetSwitchValue`, `Coordinates.Transform`, `AstroUtil.GetMoonAndSunPosition`, obsolete overloads | 4 each |
| 19 further members, among them 6 of `AstroUtil` | 1 to 3 each |

Thirteen plugins use an obsolete member of `NINA.Sequencer`, 12 of them through `ISequenceHasChanged`. That is input for the review that decision CD11 requires for the 19 sequencer members.

Two smaller results:

- **Types that occur once in the repository**: plugins reference `ProgressFactory` (Hocus Focus, Orbitals), `SendCommandTypeEnum` (Device Actions and Commands) and the PHD2 method classes (AI Weather, Manual Focuser, Phd2 Tools); no plugin references `AscomLogger`, `FloatRangeRule`, `GuideInfo`, `Hemisphere` or `MeridianCrossingAnnotationConverter`
- **A clock interface exists**: `ICustomDateTime` in `NINA.Core/Utility/CustomDateTime.cs:19` has `Now` and `UtcNow`, the repository uses it in 19 files, and 12 plugins reference it

## Sequencer

Seventy-five plugins add at least one sequence entity.

| What a plugin adds or uses | Plugins |
| --- | ---: |
| Instruction that derives from `SequenceItem` | 67 |
| Trigger that derives from `SequenceTrigger` | 28 |
| Condition that derives from `SequenceCondition` | 20 |
| Container that derives from a container class | 14 |
| References a built-in entity class; 73 classes in total | 32 |
| `ISequencerFactory` | 8 |
| `SequenceJsonConverter` | 5 |
| Attributes of `NINA.Sequencer.Generators` | 2 |

The 32 plugins that reference built-in entity classes depend on class names and public members of instructions such as `TakeExposure`, which no interface protects.

## Views and XAML

A second pass read the compiled XAML of each plugin assembly as bytes and matched the strings in it against NINA's 632 resource keys, its type names and the template key patterns. No resource was deserialized.

| What the XAML shows | Plugins |
| --- | ---: |
| Compiled XAML present | 125 |
| Exports a resource dictionary | 123 |
| Options page template | 112 |
| Sequence entity row built on `SequenceBlockView` | 63 |
| Mini sequencer template | 54 |
| Dock panel template | 50 |
| Uses a NINA brush by key | 67 |
| Uses a NINA icon geometry by key | 47 |
| Uses a NINA custom control | 46 |
| Uses a NINA converter by key | 44 |
| Uses a NINA style by key | 29 |

[plugin-ui-contributions](../headless-core/03-target-design/plugin-ui-contributions.md) has the full tables and the design that follows from them. Two limits apply to this pass: a key that a plugin defines itself under the same name as a NINA key counts as use, and keys that equal an ordinary XAML word, such as `BorderBrush`, `Stretch` or `Default`, are left out.

## What the scan cannot tell

Nine limits apply to every number on this page:

- **XAML is matched by string**: the metadata tables do not show what a view uses, so the numbers in "Views and XAML" come from a string match on the compiled XAML and not from a parse of its records; binding paths are not read at all
- **Overrides are not references**: a member that a plugin overrides or implements appears under the type, not under the member
- **Constants are not covered**: the compiler copies the value of a `const` and the numbers of an enum, so no reference remains
- **Embedded assemblies are not read**: an assembly that a plugin packs into its own file is not scanned
- **Reflection and strings are not covered**: a type named in a string, a MEF contract name or a binding path leaves no reference
- **Published is not installed**: the count is per plugin, not per user; a plugin used by a large share of users counts as 1
- **Latest version only**: an older version that users still run can reference other members
- **Unpublished plugins**: plugins distributed outside the manifest repository are not included
- **Inheritance through a plugin's own base class** is counted once, at the class that names the NINA type

## Where the data is

Three tab-separated files in `plugin-usage-scan/data` hold what the tables are built from:

- **`plugin-references.tsv`**: 28,228 rows, one per plugin and referenced type, member, base class or interface, with signature and flags
- **`plugin-packages.tsv`**: 127 rows, one per package, with version, framework, size and file counts
- **`plugin-xaml-references.tsv`**: 5,695 rows, one per plugin and XAML file, resource key, NINA type, template key, exported dictionary or WPF base class

A lookup such as "which plugins call this member" is a filter on the first file. The downloaded packages are not kept in the repository; the manifest repository and the tool reproduce them.
