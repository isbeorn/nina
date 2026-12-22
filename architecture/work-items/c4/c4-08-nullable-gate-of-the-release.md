---
title: "C4-08: Nullable gate of the release"
tags:
  - work-item
  - c4
area: work-items
status: active
contentType: Reference
---

# C4-08: Nullable gate of the release

Work item of workstream `C4` in [c4-work-items](c4-work-items.md), done in milestone `H8`, see [h8-release-gate](../../headless-core/04-milestones/h8-release-gate.md). Roadmap entry V60 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Every new assembly and every headless package (`NINA.Core` through `NINA.Plugin` and `NINA.Composition`) has project-wide `<Nullable>enable</Nullable>` with warnings as errors and 0 `#nullable disable` directives outside generated code (revised decisions CD3 and CD27)

## Complete when

1. A scan of project files shows project-wide nullable enabled with warnings as errors in every new assembly and every headless package, and 0 `#nullable disable` directives outside generated code
2. The release report states the count of `!` operators per project and the reported status of deferred Windows view and shell projects (`NINA`, `NINA.WPF.Base`, `NINA.CustomControlLibrary`)

## Does not count as complete

- A new assembly or headless package using `#nullable disable` on legacy internal files or excluding files from nullable enforcement

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
