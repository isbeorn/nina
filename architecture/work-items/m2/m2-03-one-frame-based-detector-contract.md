---
title: "M2-03: One frame-based detector contract"
tags:
  - work-item
  - m2
area: work-items
status: active
contentType: Reference
---

# M2-03: One frame-based detector contract

Work item of milestone `M2` in [m2-work-items](m2-work-items.md), from the deliverables of [m2-star-detection-in-the-pixel-core](../../image-pipeline/05-milestones/m2-star-detection-in-the-pixel-core.md). Roadmap entry V21 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `IStarDetection` is deleted, and the contract under its new name takes the frame with its layout, the parameters, progress and a cancellation token
- Results use core point types, and provenance is a required member

## Complete when

1. A search of the solution for `IStarDetection` returns nothing
2. A metadata scan finds no WPF, `System.Drawing` or Accord type in a signature of the contract and its result types
3. A detector fixture in the test project implements the contract and runs through a sequence
4. No call path renders or stretches an image for a detector

## Does not count as complete

- An adapter that runs a 3.x detector behind the new contract
- Provenance as an optional interface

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
4. none
