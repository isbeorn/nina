---
title: "M1-05: Primitives for display and statistics"
tags:
  - work-item
  - m1
area: work-items
status: active
contentType: Reference
---

# M1-05: Primitives for display and statistics

Work item of milestone `M1` in [m1-work-items](m1-work-items.md), from the deliverables of [m1-pixel-core-assembly-and-primitives](../../image-pipeline/05-milestones/m1-pixel-core-assembly-and-primitives.md). Roadmap entry V09 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Five modules: statistics and histogram, stretch table and application, debayer, preview downscale, depth and layout conversion

## Complete when

1. Every module passes its reference tests with the scalar and with the vectorized code path
2. Statistics and stretch reproduce the stored values from `M0`: integer values, histogram and stretched samples equal for mono frames, color samples within the documented tolerances, floating-point values within the stated tolerance
3. An allocation assertion per module shows no frame-sized allocation per call after warm-up

## Does not count as complete

- A vectorized code path that no test selects
- A tolerance on an integer result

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
