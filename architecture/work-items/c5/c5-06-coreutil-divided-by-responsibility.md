---
title: "C5-06: CoreUtil divided by responsibility"
tags:
  - work-item
  - c5
area: work-items
status: active
contentType: Reference
---

# C5-06: CoreUtil divided by responsibility

Work item of workstream `C5` in [c5-work-items](c5-work-items.md), done in milestone `H2`, see [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md). Roadmap entry V19 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `CoreUtil` is divided, without mutable public static fields

## Complete when

1. A scan of the former `CoreUtil` members finds no public static mutable field
2. The parts and the responsibility of each are recorded

## Does not count as complete

- A static class renamed and left whole

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
