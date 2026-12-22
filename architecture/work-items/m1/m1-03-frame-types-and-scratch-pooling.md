---
title: "M1-03: Frame types and scratch pooling"
tags:
  - work-item
  - m1
area: work-items
status: active
contentType: Reference
---

# M1-03: Frame types and scratch pooling

Work item of milestone `M1` in [m1-work-items](m1-work-items.md), from the deliverables of [m1-pixel-core-assembly-and-primitives](../../image-pipeline/05-milestones/m1-pixel-core-assembly-and-primitives.md). Roadmap entry V08 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Frame and layout types, the image buffer type, rectangle and point value types, the bounded scratch pool and the diagnostics value
- The mapping in `NINA.Image` between `SensorType` and the core layout, and from the image data object to a core frame

## Complete when

1. A test shows that the mapping to a core frame allocates no frame-sized memory
2. Tests cover the image buffer for 8-bit and 16-bit with 1 and 3 channels
3. A test shows that the scratch pool keeps no more than its bound

## Does not count as complete

- A copy of the samples inside the mapping
- A pool without a bound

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
