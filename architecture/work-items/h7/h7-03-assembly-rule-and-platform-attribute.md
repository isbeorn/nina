---
title: "H7-03: Assembly rule and platform attribute"
tags:
  - work-item
  - h7
area: work-items
status: active
contentType: Reference
---

# H7-03: Assembly rule and platform attribute

Work item of milestone `H7` in [h7-work-items](h7-work-items.md), from the deliverables of [h7-plugin-system](../../headless-core/04-milestones/h7-plugin-system.md). Roadmap entry V53a in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The loader inspects DLL metadata with `PEReader`/`MetadataReader` (without loading) to skip single-assembly Windows-only plugins and core plugins cleanly on Linux, recognizes two-assembly UI assemblies by their platform attribute (revised decisions HD13 and HD26), loads a two-assembly plugin's UI assembly into the same `PluginAssemblyLoadContext` as its logic assembly, overrides `Load(AssemblyName)` (HD19) and overrides `LoadUnmanagedDll` (HD30)

## Complete when

1. On Linux single-assembly Windows-only plugins and core plugins are skipped with a log line without crashing MEF, and the load continues
2. The WPF application loads two-assembly UI assemblies into the same load context as their logic assembly and skips UI assemblies naming another platform
3. Assemblies resolve by the 3 cases of [plugin-contract-surface](../../headless-core/03-target-design/plugin-contract-surface.md), native dependencies from the plugin folder first, and the attribute names are recorded in [plugin-ui-contributions](../../headless-core/03-target-design/plugin-ui-contributions.md)
4. A test plugin that ships its own copy of `Newtonsoft.Json` keeps the values of its `[JsonProperty]` members after a save and a load, and 2 plugins with different versions of a private dependency both work

## Does not count as complete

- Recognition by file name

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
3. none
4. none
