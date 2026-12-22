---
title: "H7: NINA.Plugin becomes platform-neutral"
tags:
  - milestones
  - h7
  - plugins
area: milestones
status: active
contentType: How-to
---

# H7: NINA.Plugin becomes platform-neutral

H7 makes the plugin loader headless and completes the contract for plugin authors. The loader composes logic contributions on any system; the Windows layer collects UI contributions. The plugin packages and the guide for authors are published. After H7 every package inside the boundary targets `net10.0`. Its work items, with the checks that complete each one, are tracked in [h7-work-items](../../work-items/h7/h7-work-items.md).

## Goal

A plugin's logic assembly loads and runs in a host without a UI, and plugin authors have everything they need to port.

## Entry criteria

Two criteria:

- **H6 is done**
- **Decision HD13 stands**: the two-assembly shape is optional, see [headless-decision-log](../02-decisions/headless-decision-log.md)

## Deliverables

Eleven deliverables, designed in [headless-plugin-system](../03-target-design/headless-plugin-system.md) and [what-changes-for-plugin-authors](../03-target-design/what-changes-for-plugin-authors.md):

- **`NINA.Composition` (working name)**: thin composition assembly above `NINA.Plugin` exposing `AddNinaHeadlessServices` (working name, decision HD17) to register `NINA.Application`, `NINA.Sequencer` and `NINA.Plugin` services for both `NINA/Utility/IoCBindings.cs` and the Linux simulated-sequence test
- **Headless loader and load context**: no resource merge, no direct NTFS call, paths from the path service, `PluginAssemblyLoadContext` overriding `Load(AssemblyName)` (decision HD19) and `LoadUnmanagedDll`/`ResolvingUnmanagedDll` anchored to the plugin directory (decision HD30)
- **UI contribution collection**: the Windows layer merges the dictionaries of loaded plugins on the UI thread, looks templates up through one resolver and logs a plugin key that equals a NINA key (decisions HD24 and HD25), see [plugin-ui-contributions](../03-target-design/plugin-ui-contributions.md)
- **Assembly rule**: the loader inspects DLL metadata with `PEReader` and `MetadataReader` without loading the assembly to skip single-assembly Windows-only plugins on Linux (decision HD13); a two-assembly UI assembly declares its UI platform with the attribute of decision HD26 and loads into the same `PluginAssemblyLoadContext` as its logic assembly
- **Concurrent loading**: plugins load concurrently with the settings store in place (decision HD9), synchronized shared `PluginLoader` collections, per-plugin staged rollback replacing index-based `plateSolverProviders.RemoveRange` (`NINA.Plugin/PluginLoader.cs:421`) and UI-thread marshaling for `MergedDictionaries.Add`
- **Plugin packages**: the headless entry package and the WPF entry package
- **Public API baseline**: recorded per package, so that every later change to the public surface is visible in review (decision HD18)
- **Supported contract surface**: which types are contracts, which side implements an interface and a stored binary test plugin, see [plugin-contract-surface](../03-target-design/plugin-contract-surface.md)
- **Guide for plugin authors**: complete, generated from the API difference and the ported built-in code
- **Plugin template**: an updated template with the two-assembly shape
- **Simulated sequence, final part**: the test loads a test plugin and runs its instruction

## Exit gates

H7 is done when 8 things hold:

- **Target**: `NINA.Plugin` and `NINA.Composition` target `net10.0`; no headless assembly from [target-package-layout](../03-target-design/target-package-layout.md) has a Windows target
- **Shared headless composition**: `NINA/Utility/IoCBindings.cs` and the Linux simulated-sequence test both call `AddNinaHeadlessServices` from `NINA.Composition` (decision HD17)
- **Linux**: the complete simulated sequence passes in the Linux job
- **Core plugins skipped cleanly on Linux**: the headless loader inspects DLL metadata with `PEReader` and `MetadataReader`, logs each Windows-only core plugin and continues on Linux
- **Core plugins and built-in entities are the worked examples**: each guide entry is backed by a change that NINA's own code needed; no third-party port is required (decision HD20)
- **Loading is safe when concurrent**: a test loads several plugins concurrently, and repeated runs show no failure
- **WPF application**: plugin templates, panels and options pages appear as before
- **Manifest check**: a plugin with a minimum application version below 4.0.0 is rejected with a clear message

## Risks

- **The guide misses a change**: mitigated by generating the API difference; contracts that only third-party plugins use have no worked example, see HR15 in [headless-risks](../05-open-items/headless-risks.md)
- **Authors do not adopt two assemblies**: a single Windows-only assembly stays valid; headless loading is an option, see HR10 in [headless-risks](../05-open-items/headless-risks.md)
- **Load order**: concurrent loading can expose plugins that depend on another plugin being loaded first; the loader needs a stated rule
