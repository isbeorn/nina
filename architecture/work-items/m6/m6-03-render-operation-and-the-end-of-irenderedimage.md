---
title: "M6-03: Render operation and the end of IRenderedImage"
tags:
  - work-item
  - m6
area: work-items
status: active
contentType: Reference
---

# M6-03: Render operation and the end of IRenderedImage

Work item of milestone `M6` in [m6-work-items](m6-work-items.md), from the deliverables of [m6-event-fan-out-and-neutral-contracts](../../image-pipeline/05-milestones/m6-event-fan-out-and-neutral-contracts.md). Roadmap entry V31 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The render operation with a buffer owned by the caller
- The last host callers of the bitmap members: TIFF saving and the decoding of TIFF, PNG, JPEG and GIF move to `Magick.NET-Q16` (decision HD31)
- `IRenderedImage`, `RenderedImage`, `IImageData.RenderBitmapSource`, `RenderImage`, `IDebayeredImage`, the 2 bitmap members of `IExposureDataFactory` and the remaining bitmap members of `ImageUtility` are deleted, without a successor type

## Complete when

1. A search of the solution for `IRenderedImage` and `IDebayeredImage` returns nothing, and a saved TIFF and a decoded file of each format equal the reference data
2. A 300-frame trace shows no full-resolution bitmap creation per frame
3. The plugin fixture subscribes to all 4 events, reads frame, analysis and preview, renders a full-resolution buffer and converts it with the helper

## Does not count as complete

- A renamed type with the members of `IRenderedImage`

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
