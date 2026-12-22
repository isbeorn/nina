---
title: "C4-04: Nullable in devices and solvers"
tags:
  - work-item
  - c4
area: work-items
status: active
contentType: Reference
---

# C4-04: Nullable in devices and solvers

Work item of workstream `C4` in [c4-work-items](c4-work-items.md), done in milestone `H4`, see [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md). Roadmap entry V40 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Project-wide `<Nullable>enable</Nullable>` with warnings as errors across `NINA.Equipment` and `NINA.PlateSolving` (revised decision CD3), and in the core plugin projects, which V34 and V35 convert

## Complete when

1. Both projects and every core plugin project build with project-wide nullable warnings as errors and 0 `#nullable disable` directives outside generated code
2. The count of `!` operators is reported, and each has a reason

## Does not count as complete

- A file excluded with `#nullable disable` outside generated code

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
