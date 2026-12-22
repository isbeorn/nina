---
title: "M7-04: Sky survey image adjustment"
tags:
  - work-item
  - m7
area: work-items
status: active
contentType: Reference
---

# M7-04: Sky survey image adjustment

Work item of milestone `M7` in [m7-work-items](m7-work-items.md), from the deliverables of [m7-accord-imaging-fork-removal](../../image-pipeline/05-milestones/m7-accord-imaging-fork-removal.md). Roadmap entry V25 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The statistics of the core and one lookup table replace the 3 Accord filters in `NASASkySurvey`, and `CacheSkySurveyImageFactory` does not use `ImageUtility.ConvertBitmap`

## Complete when

1. The 3 stored survey tiles are within the stated maximum difference per pixel
2. A search of `CacheSkySurveyImageFactory` for `ConvertBitmap` returns nothing
3. The visual comparison of the 3 tiles is recorded

## Does not count as complete

- A comparison on one tile only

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
