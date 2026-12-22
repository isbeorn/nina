---
title: "M6-05: Conversion helpers in the WPF layer"
tags:
  - work-item
  - m6
area: work-items
status: active
contentType: Reference
---

# M6-05: Conversion helpers in the WPF layer

Work item of milestone `M6` in [m6-work-items](m6-work-items.md), from the deliverables of [m6-event-fan-out-and-neutral-contracts](../../image-pipeline/05-milestones/m6-event-fan-out-and-neutral-contracts.md). Roadmap entry V31 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The extension methods that turn a core image buffer into a frozen `BitmapSource`, and a `BitmapSource` into a core image buffer

## Complete when

1. Tests cover every buffer format in both directions, and each `BitmapSource` is frozen
2. The helpers are in a Windows-layer assembly, and no pipeline contract references them

## Does not count as complete

- A helper in an assembly inside the headless boundary

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
