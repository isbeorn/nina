---
title: How the sequencing engine depends on WPF
tags:
  - current-state
  - inventory
  - sequencer
area: current-state
status: active
contentType: Reference
---

# How the sequencing engine depends on WPF

`NINA.Sequencer` has 107 C# files that import `System.Windows`. Sixty-five are views and editor code, 11 need only `ICommand`, 12 import the namespace without using it and 19 are engine classes with a real dependency. The engine's dependency comes down to 6 things: the icon type on every entity, collection views on the controllers, dispatcher calls, message boxes, `Microsoft.Win32` file dialogs and the editing journal.

## The 107 files by class

The classes follow [windows-dependency-classes](windows-dependency-classes.md):

| Class | Files | Content |
| --- | ---: | --- |
| A: UI-only | 65 | `View` (29), `Datatemplates.xaml.cs` partial classes (19), `Behaviors` (9), expression controls and converters in `Logic` (8) |
| B: entangled engine code | 19 | Listed below |
| C: nominal | 11 | Interfaces and classes that only declare `ICommand` members |
| Unused import | 12 | For example `Container/SequenceContainer.cs`, `Conditions/LoopCondition.cs` |

The project also has 40 XAML files with 122 data templates that declare a `DataType`.

## How an entity gets its icon and its template

Icons and templates reach an entity through 2 separate mechanisms, and only the icon touches the engine:

- **Metadata names the icon**: each entity class has an `ExportMetadata("Icon", "<key>")` attribute; the project has 105 of them
- **The loader resolves the key**: the key is looked up in a resource dictionary and cast to `GeometryGroup` (`NINA.Sequencer/Utility/SequenceEntityExtensions.cs:24-48`, `NINA.Plugin/PluginLoader.cs:762`)
- **The dictionary is the WPF application**: `IApplicationResourceDictionary` has one implementation, which reads `Application.Current.Resources` (`NINA.Core/Utility/ApplicationResourceDictionary.cs:21`)
- **The entity stores the geometry**: `ISequenceEntity.Icon` is a settable `GeometryGroup` (`NINA.Sequencer/Interfaces/ISequenceEntity.cs:31`), inherited by `SequenceItem`, `SequenceCondition` and `SequenceTrigger`
- **Templates are exported dictionaries**: 19 classes are `[Export(typeof(ResourceDictionary))]`; the application merges them and selects a template by entity type

The entity never references its template. The icon property is the only WPF type on the base classes that plugin authors derive from.

## Engine classes with a real WPF dependency

The 19 files of class B, plus 8 files that use fully qualified `System.Windows` or `Microsoft.Win32` names, group into 6 uses:

| Use | Files |
| --- | --- |
| `GeometryGroup` icon | `ISequenceEntity`, `SequenceItem`, `SequenceCondition`, `SequenceTrigger`, `SequenceEntityExtensions` |
| `ICollectionView` properties | `SequencerFactory.cs:81-105`, `SymbolController`, `SymbolFunctionController`, `TargetController`, `TemplateController` |
| `Application.Current` or dispatcher | The 4 controllers above, `LinkedTemplateContainer`, `LinkedTemplateContainer.Editing`, `Trigger/SafetyMonitor/TriggerOnUnsafe.cs:194` |
| Message box | `Container/SequenceRootContainer.cs:59-67,234`, `Sequencer.cs:123` |
| `Microsoft.Win32` file dialogs | `SequenceItem/Utility/ExternalScript.cs:47`, `SequenceItem/Utility/LoadImagingLayout.cs:73`, `SequenceItem/Utility/SaveSequence.cs:67` |
| Editing journal | 5 files in `Editing` that use `DispatcherTimer`, `BindingExpression` and attached properties |

Two single cases remain: `Logic/Expression.cs:306` exposes a `SolidColorBrush`, and `Logic/UserSymbol.cs:294` takes a `TextBox`.

`ICollectionView` is defined in the WPF assembly `WindowsBase`, although its namespace is `System.ComponentModel`. `ISequencerFactory` exposes 4 properties of that type (`NINA.Sequencer/Interfaces/ISequencerFactory.cs:31-34`).

## The editing journal

The folder `Editing` records user edits for undo and redo. Its architecture note states that it records changes "through the WPF editor" (`NINA.Sequencer/ARCHITECTURE.md:134`).

Five of its files observe WPF bindings directly. The journal is editor infrastructure and belongs with the views; the commands it stores (`SequenceEditCommand`) need only `ICommand`.

## Sequence files and type names

Saved sequences store type names with an assembly name, for example `"NINA.Sequencer.Container.SequentialContainer, NINA"`. The reader already maps the old assembly name: it retries with `", NINA"` replaced by `", NINA.Sequencer"` (`NINA.Sequencer/Serialization/JsonCreationConverter.cs:287-290`).

Two consequences follow for a restructuring:

- **Entity types that stay in `NINA.Sequencer` keep loading**: no file changes
- **An entity type that moves to another assembly breaks old files** unless the reader gets another mapping

## What this means for the plan

Three conclusions shape [h6-sequencer](../04-milestones/h6-sequencer.md):

- **The engine is close to headless**: 24 files need a change, and 65 files move out unchanged
- **One property blocks every plugin entity**: `ISequenceEntity.Icon`
- **Entities must not move**: the engine keeps its assembly name and namespaces, and the views leave
