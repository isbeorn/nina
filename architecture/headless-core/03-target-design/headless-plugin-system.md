---
title: How plugins load in a host without a user interface
tags:
  - target-design
  - plugins
  - loader
area: target-design
status: active
contentType: Conceptual
---

# How plugins load in a host without a user interface

The plugin loader becomes headless: it finds, checks, loads and composes plugins without a WPF application. What a plugin shows is separated from what it does. Logic contributions are composed by the headless loader; UI contributions are collected by the Windows layer. Version 4 loads plugins from the `4.0.0` folder only, so the loader has no 3.x plugin to consider.

## Two kinds of contribution

The loader composes 10 contracts today, besides the manifest, see [plugin-system-inventory](../01-current-state/plugin-system-inventory.md). Nine are logic and 1 is UI:

| Contract | Kind | Composed by |
| --- | --- | --- |
| Sequence items, conditions, triggers, containers | Logic | Headless loader |
| Sequence entity upgraders | Logic | Headless loader |
| Equipment providers | Logic | Headless loader |
| Plate solver providers | Logic | Headless loader |
| Dockable view models | Logic | Headless loader |
| Pluggable behaviors | Logic, where the behavior type is headless | Headless loader |
| `ResourceDictionary` exports with options and panel templates | UI | Windows layer |

The headless loader no longer merges dictionaries into `Application.Current.Resources` (`NINA.Plugin/PluginLoader.cs:542`). The Windows layer reads the UI contributions of each loaded plugin and merges them. [plugin-ui-contributions](plugin-ui-contributions.md) describes the view slots, the shared resources and the rules for this layer (decisions HD22 to HD28); 123 of the 127 published plugins export a dictionary.

## How a plugin divides its assemblies

By decision HD13 in [headless-decision-log](../02-decisions/headless-decision-log.md) the split is optional. A plugin that wants to load without a UI ships 2 assemblies:

- **Logic assembly, `net10.0`**: manifest, entities, view models, providers; references the headless packages only
- **UI assembly, `net10.0-windows`**: XAML templates and views; references the logic assembly and the Windows-layer packages

A headless host loads the first and skips the second. The WPF application loads both. By decisions HD13 and HD26, the UI assembly of a two-assembly plugin declares its UI platform with an assembly-level attribute, and the WPF host loads it into the same `PluginAssemblyLoadContext` as its logic assembly so runtime `Type` identity matches for WPF `DataTemplate` `DataType` lookup. A plugin that stays single-assembly and Windows-only needs no attribute: the loader inspects DLL metadata with `PEReader` and `MetadataReader` without loading the assembly, skips Windows-only assemblies on Linux and logs each skip.

## Loader behavior

Five behaviors change in the loader:

- **Folders**: plugins are read from `Plugins/4.0.0` under the `v4` data folder, and core plugins from a bundled folder in the installation directory (decisions HD7, HD10 and HD16)
- **File unblocking**: the NTFS stream removal becomes a platform service that does nothing elsewhere
- **Paths**: the data root comes from the path service, not from a static field
- **Compatibility check**: the manifest's minimum application version must be 4.0.0 or higher; the map of known incompatible 3.x plugins is not needed
- **Concurrency**: plugins load sequentially today (`NINA.Plugin/PluginLoader.cs:332`); concurrent loading requires the settings store (decision HD9) plus synchronizing shared `PluginLoader` collections, replacing index-based `plateSolverProviders.RemoveRange` rollback (`NINA.Plugin/PluginLoader.cs:421`) with per-plugin staged commits and marshaling `MergedDictionaries.Add` on the UI thread in the Windows layer

## Core plugins

Windows drivers are core plugins: maintained with NINA, bundled with the installer and updatable from the plugin repository (decision HD16). The loader treats them like any plugin, including a failed load, with 3 additions:

- **A bundled location**: a folder in the installation directory that the loader reads besides the user plugin folder
- **A precedence rule**: when a core plugin exists in both locations, the higher version loads
- **A disabled state**: a user can disable a core plugin but not uninstall it; a third-party plugin is uninstalled and has no disabled state (decision HD21)

[equipment-driver-packaging](equipment-driver-packaging.md) describes the model and [core-driver-plugins-in-3x](../04-milestones/core-driver-plugins-in-3x.md) the work that introduces it on 3.x.

## Dependencies of a plugin

A plugin may rely on the NINA packages and on the dependencies those packages declare publicly. It ships every other assembly itself (decision HD19).

- **Managed assembly isolation**: `PluginAssemblyLoadContext` (`NINA.Plugin/PluginLoader.cs:794-803`) must override `Load(AssemblyName)`, rather than hooking `Resolving` alone: NINA assemblies and their publicly declared dependencies always come from the host, and every other assembly comes from the plugin's own folder first. A second copy of `Newtonsoft.Json` or of the MEF attributes in the plugin context would hide its attributes from the host; [plugin-contract-surface](plugin-contract-surface.md) has the 3 cases
- **Native library isolation**: `PluginAssemblyLoadContext` overrides `LoadUnmanagedDll` and hooks `ResolvingUnmanagedDll` anchored to the plugin's own folder so updated core plugins load their own native binaries instead of the host copy (decision HD30)

The host can then change or drop an internal dependency without breaking a plugin. The Accord copies that some 3.x plugins bind to are the case that prompted the rule.

## Stability after 4.0

Plugin-facing contracts are planned to stay as they are after 4.0, and a minor version may contain a small break where a gap is found (decision HD18). The loader's compatibility check stays a comparison of the manifest's minimum application version with the running version. Whether such a break raises the plugin minimum version, which gives plugins a new folder, is decided per case. No separate contract version is needed, see [plugin-contract-surface](plugin-contract-surface.md).

## Composition

The loader keeps MEF for discovery in this plan. MEF comes from the `System.ComponentModel.Composition` package (`NINA.Core/NINA.Core.csproj:70`), which is not tied to Windows, so it does not block the goal. [h0-guardrails-fixtures-and-spikes](../04-milestones/h0-guardrails-fixtures-and-spikes.md) confirms that with a composition test on Linux.

Whether version 4 moves plugin discovery to a different mechanism is a cleanup question, not a headless one, and is listed in [cleanup-candidates](cleanup-candidates.md).

## Plugin settings

A plugin has 2 kinds of settings, and version 4 gives each a defined store:

- **Profile-scoped values**: `IPluginSettings` in the profile, as today, with neutral types
- **Application-scoped values**: a section of the settings store per plugin, replacing `Properties.Settings`

## Icons, panels and options pages

A dockable view model exposes its icon as neutral path data, like an entity. Its view and an options page are data templates in the plugin's UI assembly. In a headless host the view model can still exist and do its work, for example hold state that a sequence entity reads.

## What a headless host gets from a plugin

With this design, a host without a UI can use 4 things from a plugin:

- **Sequence entities**: created, cloned, validated and executed
- **Devices and solvers**: offered through the provider contracts
- **Background logic**: view models and services that react to mediator events
- **Settings**: read and written through the two stores

It cannot show a plugin's panel or options page, and decision HD4 does not ask for that.
