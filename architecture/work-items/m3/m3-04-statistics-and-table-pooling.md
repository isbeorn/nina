---
title: "M3-04: Statistics and table pooling"
tags:
  - work-item
  - m3
area: work-items
status: active
contentType: Reference
---

# M3-04: Statistics and table pooling

Work item of milestone `M3` in [m3-work-items](m3-work-items.md), from the deliverables of [m3-array-native-render-stretch-and-debayer](../../image-pipeline/05-milestones/m3-array-native-render-stretch-and-debayer.md). Roadmap entry V23 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `ImageStatistics.Create` on the statistics module of the core, with histogram and stretch tables rented from the scratch pool

## Complete when

1. `IImageStatistics` values match the stored references: integer values and histogram equal, floating-point values within the tolerance stated in `M1`
2. An allocation test shows no histogram or table allocation per frame after warm-up

## Does not count as complete

- A tolerance wider than the one stated in `M1`

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
