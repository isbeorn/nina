---
title: "M0-03: Removal of the x86 save mediator"
tags:
  - work-item
  - m0
area: work-items
status: active
contentType: Reference
---

# M0-03: Removal of the x86 save mediator

Work item of milestone `M0` in [m0-work-items](m0-work-items.md), from the deliverables of [m0-safety-net-and-baselines](../../image-pipeline/05-milestones/m0-safety-net-and-baselines.md). Roadmap entry P01 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `ImageSaveMediatorX86`, its registration and its test are deleted

## Complete when

1. A search of the solution for `ImageSaveMediatorX86` returns nothing
2. The solution builds and the test suite passes

## Does not count as complete

- The class left in place under an `[Obsolete]` attribute or behind a condition

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
