---
title: "M5-04: Thumbnails from the proxy"
tags:
  - work-item
  - m5
area: work-items
status: active
contentType: Reference
---

# M5-04: Thumbnails from the proxy

Work item of milestone `M5` in [m5-work-items](m5-work-items.md), from the deliverables of [m5-display-proxy-and-ui-thread](../../image-pipeline/05-milestones/m5-display-proxy-and-ui-thread.md). Roadmap entry V29 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `ThumbnailVM.AddThumbnail` downscales the proxy on a pool thread, freezes the result and posts one action
- Reopening a thumbnail loads the file and goes through the pipeline service

## Complete when

1. A 300-frame trace shows 0 induced background collections from `RenderTargetBitmap`
2. A search of the thumbnail path for `RenderTargetBitmap` returns nothing
3. A test reopens a thumbnail through the pipeline service

## Does not count as complete

- A thumbnail made from a full-resolution bitmap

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
