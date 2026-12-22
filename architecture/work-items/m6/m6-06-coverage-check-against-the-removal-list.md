---
title: "M6-06: Coverage check against the removal list"
tags:
  - work-item
  - m6
area: work-items
status: active
contentType: Reference
---

# M6-06: Coverage check against the removal list

Work item of milestone `M6` in [m6-work-items](m6-work-items.md), from the deliverables of [m6-event-fan-out-and-neutral-contracts](../../image-pipeline/05-milestones/m6-event-fan-out-and-neutral-contracts.md). Roadmap entry V31 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Every member on the removal list from `M0` is deleted or has a recorded reason to stay

## Complete when

1. Each row of the list is marked as deleted or names its reason, and names its replacement
2. A metadata scan of the pipeline contracts finds no WPF, `System.Drawing` or Accord type in a signature, outside the conversion helpers and the WPF view models and controls

## Does not count as complete

- A row deleted from the list in place of a resolved member

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
