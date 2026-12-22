---
title: "M2-01: The detector in the pixel core"
tags:
  - work-item
  - m2
area: work-items
status: active
contentType: Reference
---

# M2-01: The detector in the pixel core

Work item of milestone `M2` in [m2-work-items](m2-work-items.md), from the deliverables of [m2-star-detection-in-the-pixel-core](../../image-pipeline/05-milestones/m2-star-detection-in-the-pixel-core.md). Roadmap entry V20 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The entry point with frame, layout and parameters in, and stars, aggregates and diagnostics out
- Stages as separate units, scratch memory from the pool

## Complete when

1. An allocation test shows that the result list is the only allocation that survives a call
2. Each stage has its own unit test
3. The boundary test and the API baseline of the pixel core pass

## Does not count as complete

- A call into `Accord.Imaging` or a bitmap anywhere in the detector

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
