---
title: "M5-02: Viewport in the image panel"
tags:
  - work-item
  - m5
area: work-items
status: active
contentType: Reference
---

# M5-02: Viewport in the image panel

Work item of milestone `M5` in [m5-work-items](m5-work-items.md), from the deliverables of [m5-display-proxy-and-ui-thread](../../image-pipeline/05-milestones/m5-display-proxy-and-ui-thread.md). Roadmap entry V28 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The panel renders what it shows: the fit factor, the zoomed region with a pan margin, feedback during interaction, a lease on each new frame, the scaling mode and overlays in frame coordinates

## Complete when

1. At 100% zoom the buffer that the panel renders off screen equals the same region of the stretched full-resolution frame, pixel for pixel, on a mono and on a color frame
2. The panel holds no full-resolution bitmap, and the UI thread converts none
3. A 300-frame trace shows no `get_DUCECompatiblePtr` time above 1 ms per frame and 0 `SynchronizationContext.Send` waits per frame
4. UI-thread busy share is below the threshold set in `M0`, at fit and at 100% zoom
5. The removal list records `IImageControlVM.Image`, `IImageControlVM.RenderedImage`, `Thumbnail.ThumbnailImage` and the changed `SetImage` members of `IImagingMediator` and `IImagingVM`

## Does not count as complete

- A full-resolution bitmap kept in memory for zooming
- A scaled-up preview left as the final image at 100% zoom or beyond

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
5. none
