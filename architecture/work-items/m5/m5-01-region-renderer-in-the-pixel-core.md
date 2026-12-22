---
title: "M5-01: Region renderer in the pixel core"
tags:
  - work-item
  - m5
area: work-items
status: active
contentType: Reference
---

# M5-01: Region renderer in the pixel core

Work item of milestone `M5` in [m5-work-items](m5-work-items.md), from the deliverables of [m5-display-proxy-and-ui-thread](../../image-pipeline/05-milestones/m5-display-proxy-and-ui-thread.md). Roadmap entry V28 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The render module with frame, region, integer downscale factor and stretch tables in, and an 8-bit buffer out
- Color frames debayer the requested region only, aligned to the mosaic

## Complete when

1. Reference tests show that a region render equals the same region of a full render, for mono and color and for regions at odd offsets
2. The benchmark is recorded for a fit-to-panel render at 3 frame sizes and for a 100% region at 3 panel sizes
3. The choice of the downscale method for color is recorded with its measured quality and time

## Does not count as complete

- A region render that renders the full frame and crops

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
