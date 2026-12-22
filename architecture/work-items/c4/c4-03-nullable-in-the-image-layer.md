---
title: "C4-03: Nullable in the image layer"
tags:
  - work-item
  - c4
area: work-items
status: active
contentType: Reference
---

# C4-03: Nullable in the image layer

Work item of workstream `C4` in [c4-work-items](c4-work-items.md), done in milestone `H3`, see [h3-image-library](../../headless-core/04-milestones/h3-image-library.md). Roadmap entry V37 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `NINA.Image` and `NINA.MGEN` turn the feature on

## Complete when

1. Both projects build with nullable warnings as errors
2. The count of `!` operators and of disabled regions is reported, and each disabled region has a reason

## Does not count as complete

- A `!` where a null can arrive at run time

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
