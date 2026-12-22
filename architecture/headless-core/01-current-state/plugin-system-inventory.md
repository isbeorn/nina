---
title: What the plugin loader does that needs Windows or WPF
tags:
  - current-state
  - inventory
  - plugins
area: current-state
status: active
contentType: Reference
---

# What the plugin loader does that needs Windows or WPF

`NINA.Plugin` has 25 C# files, and one of them imports `System.Windows`. The loader's own Windows dependencies are 3 lines of behavior: it merges plugin resource dictionaries into the WPF application, it casts icons to WPF geometry and it removes an NTFS stream. The larger dependency is indirect: the `NINA.Plugin` package references every other library, so every plugin compiles against WPF.

## What the loader composes

`PluginLoader` composes 11 contract types through MEF (`NINA.Plugin/PluginLoader.cs:818-855`). Nine of them describe behavior, and 2 describe UI:

| Contract | Kind | WPF in the contract |
| --- | --- | --- |
| `IPluginManifest` | Behavior | None |
| `ISequenceItem`, `ISequenceCondition`, `ISequenceTrigger`, `ISequenceContainer` | Behavior | `Icon` of type `GeometryGroup` |
| `ISequenceEntityUpgrader` | Behavior | None |
| `IPlateSolverProvider` | Behavior | None |
| `IPluggableBehavior` | Behavior | Depends on the behavior; star detection is covered by the image pipeline plan |
| `IEquipmentProvider` | Behavior | None found; inferred from the interface |
| `IDockableVM` | UI | `ImageGeometry` of type `GeometryGroup` |
| `ResourceDictionary` | UI | The type itself |

The loader exports about 40 host services into the MEF container for plugins to import (`PluginLoader.cs:583-623`). They include UI-facing ones such as `IApplicationResourceDictionary`, `IImageControlVM`, `IWindowServiceFactory` and `IOptionsVM`.

## Windows-specific behavior in the loader

Three behaviors need Windows or WPF:

- **Resource merge**: each composed `ResourceDictionary` is added to `Application.Current.Resources.MergedDictionaries` (`PluginLoader.cs:542`)
- **Icon cast**: the icon key from an entity's metadata is resolved and cast to `GeometryGroup` (`PluginLoader.cs:762`)
- **Unblocking**: the loader deletes the `Zone.Identifier` alternate data stream of a plugin file with the package `Trinet.Core.IO.Ntfs` (`PluginLoader.cs:355-356`)

The rest is platform-neutral. Plugins load into a custom `AssemblyLoadContext` (`PluginLoader.cs:794-803`), and installation, fetching and manifest reading use no Windows API.

Plugin folders derive from `Environment.SpecialFolder.LocalApplicationData` (`NINA.Core/Utility/CoreUtil.cs:33`, `NINA.Plugin/Constants.cs:21-27`). The API works on every platform and yields a different location.

## The contract types plugins implement

The types in `NINA.Plugin` itself have no WPF member: `IPluginManifest`, `PluginBase`, `IPluginVersion`, `IPluginDescription`, `IPluginInstallerDetails` and the message broker interfaces.

A plugin's WPF dependency comes from what it implements elsewhere:

- **Sequence entities**: the icon property
- **Dockable panels**: the geometry property and a data template
- **Options page**: a data template in a resource dictionary, found by the plugin's name
- **Device drivers and pluggable behaviors**: the contracts in `NINA.Equipment` and `NINA.Image`

## How a plugin is built today

A plugin is one assembly that targets `net10.0-windows` and references the `NINA.Plugin` package. Logic, view models, converters and XAML resources are compiled together.

This has a consequence for a headless host. MEF inspects every type in the assembly, and a type that derives from `ResourceDictionary` cannot load on a platform without WPF. A single-assembly plugin with any XAML is therefore Windows-only as a whole, whatever its sequence entities do.

Compatibility is gated by one value: the manifest's `MinimumApplicationVersion` (`NINA.Plugin/Interfaces/IPluginManifest.cs:81`).

## What this means for the plan

Three conclusions shape [h7-plugin-system](../04-milestones/h7-plugin-system.md):

- **The loader changes little**: 3 behaviors move behind a UI hook or a platform check
- **The package graph changes much**: plugin authors need a headless package and a WPF package instead of one
- **Plugin structure decides headless capability**: see decision HD13 in [headless-decision-log](../02-decisions/headless-decision-log.md)
