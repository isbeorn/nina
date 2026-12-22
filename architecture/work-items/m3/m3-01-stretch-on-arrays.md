---
title: "M3-01: Stretch on arrays"
tags:
  - work-item
  - m3
area: work-items
status: active
contentType: Reference
---

# M3-01: Stretch on arrays

Work item of milestone `M3` in [m3-work-items](m3-work-items.md), from the deliverables of [m3-array-native-render-stretch-and-debayer](../../image-pipeline/05-milestones/m3-array-native-render-stretch-and-debayer.md). Roadmap entry V22 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The stretch as a table applied to frame samples: mono, and color both linked and unlinked
- `ColorRemappingGeneral` and the `ImageUtility` members that take or return `Bitmap` or `BitmapSource` for stretching are deleted

## Complete when

1. Stretched samples equal the stored hashes from `M0` for the mono reference frames and are within the documented tolerances for the color frames
2. A search of the solution for `ColorRemappingGeneral` returns nothing, and the removal list records it
3. A trace shows no GDI+ bitmap in the stretch path

## Does not count as complete

- The GDI+ path kept as a fallback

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
