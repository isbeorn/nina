---
title: "M5-05: Posted history updates"
tags:
  - work-item
  - m5
area: work-items
status: active
contentType: Reference
---

# M5-05: Posted history updates

Work item of milestone `M5` in [m5-work-items](m5-work-items.md), from the deliverables of [m5-display-proxy-and-ui-thread](../../image-pipeline/05-milestones/m5-display-proxy-and-ui-thread.md). Roadmap entry V29 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `ImageHistoryVM.AppendImageProperties` and the autofocus point path post one action per frame

## Complete when

1. A trace shows one post per frame from these paths and no synchronous dispatcher call
2. The history tests pass

## Does not count as complete

- A change to `AsyncObservableCollection`

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
