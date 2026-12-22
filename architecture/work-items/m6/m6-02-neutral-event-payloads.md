---
title: "M6-02: Neutral event payloads"
tags:
  - work-item
  - m6
area: work-items
status: active
contentType: Reference
---

# M6-02: Neutral event payloads

Work item of milestone `M6` in [m6-work-items](m6-work-items.md), from the deliverables of [m6-event-fan-out-and-neutral-contracts](../../image-pipeline/05-milestones/m6-event-fan-out-and-neutral-contracts.md). Roadmap entry V30 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `ImageSaveFailedEventArgs` hands out its frame through a scoped view
- The 4 event argument types offer frame, analysis and preview with pixel core and base class library types only
- The 3 bitmap members are deleted, and the built-in thumbnail and history consumers read the new members

## Complete when

1. A metadata scan finds no WPF, `System.Drawing` or Accord type in a signature of the 4 argument types
2. A search of the solution for the 3 deleted members returns nothing
3. The minimum width of the preview is documented and asserted in a test

## Does not count as complete

- A bitmap member kept and marked obsolete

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
