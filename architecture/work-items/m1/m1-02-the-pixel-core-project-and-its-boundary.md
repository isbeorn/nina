---
title: "M1-02: The pixel core project and its boundary"
tags:
  - work-item
  - m1
area: work-items
status: active
contentType: Reference
---

# M1-02: The pixel core project and its boundary

Work item of milestone `M1` in [m1-work-items](m1-work-items.md), from the deliverables of [m1-pixel-core-assembly-and-primitives](../../image-pipeline/05-milestones/m1-pixel-core-assembly-and-primitives.md). Roadmap entry V08 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `NINA.PixelCore` on `net10.0` with unsafe code allowed, nullable on with warnings as errors, and no reference beyond the base class library
- `InternalsVisibleTo` for `NINA.Test` and `NINA.Benchmark` only

## Complete when

1. The boundary test fails when a reference outside the base class library is added on purpose
2. The project builds on Windows and on Linux
3. The project file has no package reference

## Does not count as complete

- A list of permitted references in the boundary test
- `InternalsVisibleTo` for a host assembly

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
