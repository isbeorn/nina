---
title: "C2-06: The event fan-out as a boundary"
tags:
  - work-item
  - c2
area: work-items
status: active
contentType: Reference
---

# C2-06: The event fan-out as a boundary

Work item of workstream `C2` in [c2-work-items](c2-work-items.md), starting in `M6` (`V30`) for `ImageSaved` and completing across device and plugin events in `H4` to `H7`, see [h7-plugin-system](../../headless-core/04-milestones/h7-plugin-system.md). Roadmap entry V30 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers the shared fan-out boundary. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- An exception in a subscriber of an image or device event is logged with the type name of the subscriber and reaches no other subscriber and not the raiser

## Complete when

1. A test with a throwing subscriber shows the log entry and the delivery to the others
2. Every event that plugins subscribe to goes through the boundary; the list of events is recorded

## Does not count as complete

- A boundary for `ImageSaved` only

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
