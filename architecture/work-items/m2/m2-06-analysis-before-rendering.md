---
title: "M2-06: Analysis before rendering"
tags:
  - work-item
  - m2
area: work-items
status: active
contentType: Reference
---

# M2-06: Analysis before rendering

Work item of milestone `M2` in [m2-work-items](m2-work-items.md), from the deliverables of [m2-star-detection-in-the-pixel-core](../../image-pipeline/05-milestones/m2-star-detection-in-the-pixel-core.md). Roadmap entry V21 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Detection runs on the frame before any rendering, and no stretch is forced for detection

## Complete when

1. A 300-frame trace shows no `Accord.Imaging` frame and no full-frame bitmap allocation during analysis
2. A test shows that prepare with detection on and stretch off creates no stretched image

## Does not count as complete

- A stretch that still runs and whose result is discarded

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
