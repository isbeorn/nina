---
title: "C4-05: Nullable in the application layer"
tags:
  - work-item
  - c4
area: work-items
status: active
contentType: Reference
---

# C4-05: Nullable in the application layer

Work item of workstream `C4` in [c4-work-items](c4-work-items.md), done in milestone `H5`, see [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md). Roadmap entry V46 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Project-wide `<Nullable>enable</Nullable>` with warnings as errors across `NINA.Application` (`NINA.WPF.Base` stays deferred past 4.0 and reported per revised decisions CD3 and CD27)

## Complete when

1. `NINA.Application` builds with project-wide nullable warnings as errors and 0 `#nullable disable` directives outside generated code
2. The count of `!` operators and the deferred `NINA.WPF.Base` status are reported

## Does not count as complete

- A view model member declared non-null that a binding reads before it is set

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
