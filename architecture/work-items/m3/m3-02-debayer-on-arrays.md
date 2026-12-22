---
title: "M3-02: Debayer on arrays"
tags:
  - work-item
  - m3
area: work-items
status: active
contentType: Reference
---

# M3-02: Debayer on arrays

Work item of milestone `M3` in [m3-work-items](m3-work-items.md), from the deliverables of [m3-array-native-render-stretch-and-debayer](../../image-pipeline/05-milestones/m3-array-native-render-stretch-and-debayer.md). Roadmap entry V22 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The debayer of the pixel core writes color and luminance planes directly, with `saveColorChannels`, `saveLumChannel` and all 8 layouts
- `BayerFilter16bpp` is deleted

## Complete when

1. Reference tests pass for each of the 8 layouts
2. The output for both option flags is within the documented tolerances of the regression reference
3. A search of the solution for `BayerFilter16bpp` returns nothing, and the removal list records it

## Does not count as complete

- A layout without a reference test of its own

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
