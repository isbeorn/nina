---
title: "M2-05: Deletion of NINA v1"
tags:
  - work-item
  - m2
area: work-items
status: active
contentType: Reference
---

# M2-05: Deletion of NINA v1

Work item of milestone `M2` in [m2-work-items](m2-work-items.md), from the deliverables of [m2-star-detection-in-the-pixel-core](../../image-pipeline/05-milestones/m2-star-detection-in-the-pixel-core.md). Roadmap entry V21 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The v1 detector with its nested types and helpers, `NoBlurCannyEdgeDetector`, the `ImageUtility` members that only v1 calls, and the v1 tests

## Complete when

1. A search of the solution for `NoBlurCannyEdgeDetector` and for the v1 detector class returns nothing
2. A test loads a 3.x profile that names NINA v1, and detection runs with NINA v2 on every path that reads the selection
3. The removal list records each removed public member

## Does not count as complete

- NINA v1 code kept behind a setting or inside a test helper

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
