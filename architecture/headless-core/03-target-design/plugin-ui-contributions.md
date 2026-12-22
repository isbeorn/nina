---
title: How plugins contribute views, on Windows and on other platforms
tags:
  - target-design
  - plugins
  - xaml
  - wpf
area: target-design
status: active
contentType: Conceptual
---

# How plugins contribute views, on Windows and on other platforms

Plugins put their user interface into NINA through WPF resource dictionaries: data templates for dock panels, options pages and sequence entities, built with NINA's brushes, icons, converters, styles and controls. Of the 127 published plugins, 125 contain compiled XAML and 123 export at least one dictionary. This surface has no contract today: it is a set of string keys in one global dictionary. This page describes the mechanism, what the published plugins use, how the Windows application serves these contributions in version 4 and what another UI platform would need. Decisions HD13, HD15 and HD22 to HD28 in [headless-decision-log](../02-decisions/headless-decision-log.md) fix the rules; the owner made the last 7 on 2026-12-20. Details that are still proposed are marked as such.

## How a plugin puts a view into NINA today

Four mechanisms exist, and all of them resolve through `Application.Current.Resources`.

- **Exported dictionaries**: a plugin exports classes of type `ResourceDictionary`; the loader merges each one into the application resources (`NINA.Plugin/PluginLoader.cs:541-543`, import at `:844-845`)
- **Keyed view slots**: a selector builds a key from a type name and a postfix and reads the template with that key. `NINA.WPF.Base/Utility/DataTemplatePostfix.cs:21-86` defines 16 postfixes
- **Typed templates for sequence entities**: a `DataTemplate` with `DataType` set to the entity class; WPF finds it by type. Twenty-one XAML files of the sequencer contain 116 of these
- **Shared resources and controls**: a plugin's XAML refers to NINA's brushes, icon geometries, converters and styles by key, and to NINA's controls by type. `NINA/App.xaml:17-52` merges the dictionaries that define them

The 16 keyed slots:

| Slot | Key | Read by |
| --- | --- | --- |
| Dock panel in the imaging tab | View model type name + `_Dockable` | `NINA/Utility/PaneTemplateSelector.cs:145` |
| Entity in the mini sequencer | Entity type name + `_Mini` | `NINA.Sequencer/View/MiniSequencer/MiniSequencerDataTemplateSelector.cs:47` |
| Options page of a plugin | Plugin name + `_Options` | `NINA/ViewModel/Plugins/PluginOptionsDataTemplateSelector.cs:31` |
| Details and settings of a device, 13 slots | Device type name + a postfix per device kind | `NINA/View/Equipment/Camera/CameraTemplateSelector.cs:67` and the generic selector |

Three properties of this mechanism matter for version 4:

- **One global namespace**: every key of NINA and of every plugin is in one dictionary. A dictionary merged later wins, so a plugin that defines a key NINA also defines replaces NINA's resource for the whole application
- **Lookups in library code**: 80 places outside the tests read application resources, 34 of them in assemblies inside the headless boundary (`NINA.Core` 19, `NINA.Astrometry` 8, `NINA.Sequencer` 5, `NINA.Profile` 1, `NINA.Plugin` 1)
- **Vendor views are compiled in**: `CameraTemplateSelector.cs:41-66` tests for 12 device classes by type before it tries the slot; 4 more selectors do the same for filter wheels, focusers, guiders and switches

## What the published plugins use

The numbers come from the compiled XAML of the 127 published plugins, read as bytes; [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md) describes the method and its limits.

| What a plugin contributes | Plugins | Count |
| --- | ---: | --- |
| Compiled XAML | 125 | 478 files |
| Exported dictionary | 123 | 303 dictionaries |
| Options page, `_Options` | 112 | 120 templates |
| Sequence entity row built on `SequenceBlockView` | 63 | Not counted per template |
| Mini sequencer template, `_Mini` | 54 | 176 templates |
| Dock panel, `_Dockable` | 50 | 78 templates |
| Device settings, `_FocuserSettings` | 2 | 4 templates |
| The other 12 device slots | 0 | None |
| Own `UserControl` or `Window` | 46 | 125 classes |
| Own value converters | 40 | 199 classes |

What plugin XAML takes from NINA:

| NINA resource or type | Plugins | Used of defined |
| --- | ---: | --- |
| Brushes by key, such as `ButtonForegroundBrush` (53) and `PrimaryBrush` (50) | 67 | 16 of 31 |
| Icon geometries by key, such as `CancelSVG` and `DotsSVG` (19 each) | 47 | 75 of 169 in `SVGDictionary.xaml` (172 total geometry resources), without one plugin that names 164 |
| Converters by key, such as `BooleanToVisibilityCollapsedConverter` (28) | 44 | 47 of 79 |
| Styles by key, such as `BackgroundButton` (11) | 29 | 25 of 76 |
| Sequencer views: `SequenceBlockView` (63), `MiniSequenceItem` (47) | 63 | 14 types |
| Custom controls: `UnitTextBox` (31), `CancellableButton` (19), `HintTextBox` (16) | 46 | 12 types |
| `LocExtension` for localized text | 33 | 1 type |
| Validation rules | 30 | 24 types |
| Behaviors, among them the drag and drop behaviors of the sequencer | 15 | 5 types |
| `AltitudeChart` (10) and `ImageView` (5) | 14 | 2 types |

Ninety-five plugins use at least one NINA brush, icon, converter, style or control, from XAML or by key in code. With the view slots the number is 125. The brush count leaves out `BorderBrush`, because the key equals a WPF property name and the scan cannot tell the two apart.

The XAML also names the assembly of each NINA type it uses. `NINA.Sequencer` is named by 68 plugins, `NINA.Core` by 56, `NINA.CustomControlLibrary` by 51 and `NINA.WPF.Base` by 32. Every type that moves to a Windows-layer assembly changes that name in the plugin's XAML.

## What this means for version 4

Four consequences follow from the mechanism and the numbers:

- **The XAML surface is a plugin contract as wide as the code contract.** Keys, slots and controls are used by more plugins than the image contracts, and nothing lists them or checks them
- **The loader cannot stay the place that merges.** It is headless in version 4; [headless-plugin-system](headless-plugin-system.md) moves the merge to the Windows layer
- **The sequencer rows depend on views that move.** `SequenceBlockView` and the mini sequencer views go to `NINA.Sequencer.WPF` in milestone `H6`, which changes the XAML of 68 plugins
- **A plugin's logic can sit in its views.** Forty plugins ship 199 converters and 46 ship their own controls or windows; whatever those compute is out of reach for a host without WPF

## How the Windows application serves plugin views in version 4

The Windows application keeps the mechanism plugin authors know and makes it a contract. Seven rules apply; each names the decision behind it, or says that it is a proposed detail.

### Rule 1: dictionaries stay the unit of contribution

A plugin exports `ResourceDictionary` classes as today. They live in the plugin's single Windows assembly or in its UI assembly (decision HD13). The Windows layer composes these exports for each loaded plugin and merges them into the application-wide resources on the UI thread (decision HD25), keeping concurrent plugin loading safe; the headless loader does not see them.

### Rule 2: view slots are a named list

The 16 postfixes and the typed entity template become the documented list of view slots, with the type each slot expects as its data context. The list is part of the contract of decision HD22, and adding a slot is an addition to it.

### Rule 3: one resolver looks templates up

One service in the Windows layer answers "the template for this object in this slot". The selector classes that look for a plugin template call it and no longer read `Application.Current.Resources`. It gives one place for the template that is shown when a plugin template fails to load, for the log entry and for a test. This rule is a proposed detail of the implementation; no decision names it.

### Rule 4: a device view comes from a slot only

By decision HD28 the views for vendor devices move into the core plugins and register under the device slots. The type tests in the 5 device selectors are removed, and the views of the drivers that stay in NINA register under the same slots. The 12 device slots that no published plugin uses get their first users this way.

### Rule 5: shared resources are a published set with a baseline

By decision HD22 the brushes, icon geometries, converters, styles and controls that plugins may use are listed, and CI compares the list with the build. A key or control on the list is renamed or removed only as a contract change. Everything the scan found in use is on the list at the start.

### Rule 6: plugin XAML names the assembly, so a type's assembly is settled before 4.0

By decision HD23 plugin XAML keeps the form it has today:

```xml
<!-- 3.x -->
xmlns:seq="clr-namespace:NINA.View.Sequencer;assembly=NINA.Sequencer"
<!-- version 4; the assembly name is a working name -->
xmlns:seq="clr-namespace:NINA.View.Sequencer;assembly=NINA.Sequencer.WPF"
```

Each plugin changes these names once for version 4. After 4.0, a type that moves to another assembly breaks every XAML file that names it, and the author sees it only at the next build of the plugin. Two measures follow:

- **The baseline records the assembly of each type** on the published list, so that a move shows up in review as a contract change
- **The Windows-layer assembly of each XAML-facing type is chosen before 4.0**, with the layout in [target-package-layout](target-package-layout.md); the 99 NINA types that plugin XAML names today are the first to place

### Rule 7: a plugin key that equals a NINA key is logged

By decision HD24 a plugin dictionary that defines a key from the published set loads as today, and the log names the plugin and the key. Plugin authors are asked to prefix their own keys with the plugin's name.

Icons follow decision HD15: the entity or view model exposes path data. The Windows layer still offers the icon geometries under their 169 keys from `SVGDictionary.xaml` (172 total geometry resources), built from the icon catalog, so that plugin XAML which uses `CancelSVG` keeps working.

## What a host without WPF gets from a plugin

A host without a UI, or with another UI, has the logic assembly of a plugin and none of its XAML. Two rules for plugin logic apply, both in [what-changes-for-plugin-authors](what-changes-for-plugin-authors.md):

- **No UI access from logic**: no `Application.Current`, no dispatcher, no resource lookup
- **Prompts state their unattended answer**

By decision HD27 there is no third rule. A plugin may keep logic in converters, validation rules in XAML and code-behind. Forty published plugins ship 199 converters and 46 ship their own controls or windows; what those compute stays out of reach for a host without WPF, and that is accepted.

## How another UI platform would work

Decision HD4 builds no other host, so nothing in this section is planned work. It states what the version 4 contracts allow.

### What can be shared and what cannot

| Part | Shared across platforms | Why |
| --- | --- | --- |
| Entities, view models, providers, settings | Yes | Logic assembly, `net10.0` |
| Icons | Yes | Path data (decision HD15) |
| Theme colors | Yes | The color schema of the profile holds them, as neutral colors after milestone `H2`; a platform builds its brushes from the roles `Primary`, `Background`, `ButtonForeground` and the others |
| Localized text | Yes | `Loc` is headless; only the markup extension is WPF |
| Data templates, styles, control templates | No | Each UI framework has its own markup and controls |
| Converters, behaviors, custom controls | No | They derive from WPF types |

The brush keys are the names of the color roles today. Keeping those names as the role names gives every platform the same vocabulary.

### A UI framework without XAML

Nothing below the UI layer needs XAML. After milestone `H7` the headless packages contain no XAML file, no resource dictionary and no template, and what a view gets from them is plain .NET:

- **State and actions**: properties with `INotifyPropertyChanged`, `ICommand` and observable collections, the only UI-related types [headless-application-layer](headless-application-layer.md) allows on a view model
- **Pictures and charts**: pixel buffers and data series, not bitmaps or plot models
- **Icons, colors and text**: path data, neutral colors and localized strings
- **Requests to the user**: the prompt and dialog seams in [ui-seams](ui-seams.md), which pass a view model and not a window

Everything on this page that has XAML in it belongs to the Windows layer: dictionaries, view slots by key, the baseline of resource keys and the assembly names in plugin XAML (decisions HD22 to HD25 and HD28). Another framework inherits none of it. An immediate-mode UI, a terminal UI or a web front end decides in its own way which view it shows for an entity, a panel or a device, and writes those views in its own form.

Two things such a framework does not get, both by decision and not by oversight: a generated view for an object it has no view for (decision HD27), and a list of places for plugin views, because the view slots describe the layout of the Windows application and not a rule of the core.

### One UI assembly per platform

A plugin that supports a platform ships a UI assembly for it beside its logic assembly:

```text
MyPlugin.dll          logic, net10.0, loads in every host
MyPlugin.WPF.dll      views for the Windows application
MyPlugin.<Other>.dll  views for another platform, if the author writes them
```

By decision HD26 each UI assembly in a two-assembly plugin declares its platform with an assembly-level attribute. A host loads the logic assembly and the UI assemblies that name its platform, and skips the others. On Windows, the UI assembly loads into the same `PluginAssemblyLoadContext` as its logic assembly so runtime `Type` identity matches for WPF `DataTemplate` `DataType` lookup. The file names above are a habit and not a rule. The name of the attribute and of the value for the Windows application are open details.

A plugin that stays one Windows-only assembly needs no attribute: the loader inspects DLL metadata with `PEReader` and `MetadataReader` without loading the assembly, loads it in the WPF application and skips it on Linux (decisions HD13 and HD26).

### A plugin without views for the platform

A plugin written for the Windows application has no views for another platform on the day that platform appears. By decision HD27 version 4.0 defines no description from which a host could generate a view. Such a plugin then does one thing:

- **It runs without a view**: the entity executes, the device connects and the view model does its background work, which the headless tests of milestones `H4` to `H7` prove

An entity of that plugin can be part of a stored sequence and run, but the other platform has no editor for its settings. A dock panel or an options page of that plugin is absent. A later platform therefore means work for each plugin author: views for the platform, and logic that sits in WPF views moved into the view model first.

## What the owner decided

Seven decisions of 2026-12-20, two of them against the recommendation of the analysis:

| Point | Decision | Recorded as |
| --- | --- | --- |
| The XAML surface as a contract with a baseline in CI | Yes | HD22 |
| How plugin XAML refers to NINA types | Assembly names as today; differs from the recommendation | HD23 |
| A plugin key that equals a NINA key | Logged | HD24 |
| Scope of plugin dictionaries | Application-wide, as today | HD25 |
| How a host finds the UI assembly for its platform | An assembly attribute | HD26 |
| Description contract for generated views, and a rule for logic in views | Neither; differs from the recommendation | HD27 |
| Device views | View slots only | HD28 |

Three details are still proposed: the resolver of rule 3, the name of the platform attribute, and the form of the baseline file.

## Where this is on the roadmap

Six groups of entries in [00-Roadmap-Index](../../roadmap/00-Roadmap-Index.md) cover the work:

- **P06**: the baseline gains the list of resource keys, view slots and controls, each control with its assembly
- **P15 to P21**: each core plugin takes its vendor views and registers them under the device slots, and the device selectors lose their type tests
- **V14b and V47**: the types that plugin XAML names get their final Windows-layer assembly when they move
- **V53b**: the Windows layer collects dictionaries, reads the platform attribute and logs a plugin key that equals a NINA key; the resolver replaces the direct lookups
- **V55**: the plugin template has the platform attribute and the version 4 assembly names
- **V57**: the guide lists the view slots, the published resources and the assembly name of each type
