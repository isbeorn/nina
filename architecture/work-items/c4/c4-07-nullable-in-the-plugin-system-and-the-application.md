---
title: "C4-07: Nullable in the plugin system and the application"
tags:
  - work-item
  - c4
area: work-items
status: active
contentType: Reference
---

# C4-07: Nullable in the plugin system and the application

Work item of workstream `C4` in [c4-work-items](c4-work-items.md), done in milestone `H7`, see [h7-plugin-system](../../headless-core/04-milestones/h7-plugin-system.md). Roadmap entry V56 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Project-wide `<Nullable>enable</Nullable>` with warnings as errors across `NINA.Plugin` and `NINA.Composition` (`NINA` and `NINA.CustomControlLibrary` stay deferred past 4.0 and reported per revised decisions CD3 and CD27)

## Complete when

1. `NINA.Plugin` and `NINA.Composition` build with project-wide nullable warnings as errors and 0 `#nullable disable` directives outside generated code
2. The count of `!` operators and the deferred status of `NINA`, `NINA.WPF.Base` and `NINA.CustomControlLibrary` are reported

## Does not count as complete

- A project that sets the feature to annotations only

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
