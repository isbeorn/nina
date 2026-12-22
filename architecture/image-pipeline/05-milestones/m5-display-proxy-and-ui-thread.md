---
title: "Milestone 5: display proxy and UI thread"
tags:
  - milestones
  - m5
  - display
  - ui-thread
area: milestones
status: active
contentType: Reference
---

# Milestone 5: display proxy and UI thread

Milestone 5 takes per-frame pixel work off the UI thread. The image panel becomes a viewport that a pool thread renders from the frame: a preview proxy when the image fits, the visible region at original resolution when zoomed in. Thumbnails derive from the proxy and history updates are posted instead of awaited. Its work items, with the checks that complete each one, are tracked in [m5-work-items](../../work-items/m5/m5-work-items.md).

## Goal and entry criteria

After `M5`, the UI thread performs 3 assignments per frame and no full-frame conversion. Two entry criteria apply: [m4-frame-pipeline-and-save-decoupling](m4-frame-pipeline-and-save-decoupling.md) and [m7-accord-imaging-fork-removal](m7-accord-imaging-fork-removal.md) (V25) are complete.

## Deliverables

### Region renderer in the pixel core

Add the render module described in [display-and-ui-thread](../04-target-design/display-and-ui-thread.md):

- **Input**: frame, region, integer downscale factor, stretch tables
- **Output**: 8-bit `Bgr32` or `Pbgra32` buffer matching WPF's native composition format, avoiding per-frame conversion in `get_DUCECompatiblePtr`
- **Color frames**: debayer the requested region only, aligned to the mosaic; for downscaled output, average same-color samples or debayer first, chosen by measured quality and time
- **Benchmark**: time and allocation for a fit-to-panel render at 6.5 MP, 26 MP and 61 MP, and for a 100% region at 3 panel sizes

### Viewport in the image panel

Replace scroll-and-scale of one full bitmap with a viewport for the imaging panel:

- **Fit**: cap proxy width to 1x to 1.5x the panel's device-pixel width with a fixed ceiling (such as 2,048 to 3,200 pixels) so 1440p and 4K panels (1,564 device pixels wide and above) still downscale 26 MP frames instead of forcing factor 1
- **Zoomed in**: the visible region plus a pan margin, at the factor that keeps the output within that target size; factor 1 at and beyond 100%
- **Interaction**: scale the current image at once for feedback, request a render, replace when it arrives; cancel requests that a newer one supersedes
- **New frame**: render the current viewport from the new frame, at any zoom level; the panel takes a lease on the new frame and releases the one it replaces (decision D25 in [decision-log](../03-decisions/decision-log.md))
- **Pixel format**: `Bgr32` or `Pbgra32`, confirmed by a trace that shows no time in `get_DUCECompatiblePtr` above 1 ms per frame
- **Scaling mode**: review `BitmapScalingMode="HighQuality"` in `NINA.WPF.Base/View/ImageView.xaml:217`; choose the mode for magnification beyond 100%
- **Overlays**: crosshair, sub-sample rectangle and on-screen star annotations render as UI viewport overlays in frame coordinates using the viewport transform
- **Bitmap input stays**: the `ImageView` control keeps accepting a finished `BitmapSource` for plugin views; the flat wizard moves to the viewport, because it shows the image of the panel; the control is a WPF control, not a pipeline contract

### Inspection features on frame regions

Move the features that need original pixels to frame regions:

- **Pixel peeper**: read a region from the frame array
- **Aberration inspector**: render its regions from the frame, after a review of the current implementation
- **Bahtinov analyzer**: read a frame region from core samples; in the unified roadmap ([00-Roadmap-Index](../../roadmap/00-Roadmap-Index.md)), `M7` (V24 and V25) ports Bahtinov analysis before `M5` (V28 and V29), so the analyzer never depends on the removed `IImageControlVM.Image`

### Thumbnails from the proxy

Rewrite `ThumbnailVM.AddThumbnail` so that it downscales the proxy on a pool thread, freezes the result and posts one action that adds the `Thumbnail`. Remove `RenderTargetBitmap` from this path. Reopening a thumbnail keeps loading the file and goes through the pipeline service.

### Posted history updates

Change `ImageHistoryVM.AppendImageProperties` and the auto-focus point path to post one action per frame. Leave `AsyncObservableCollection` unchanged.

## Exit gates

`M5` is complete when all 8 statements hold:

1. A 300-frame trace shows no `get_DUCECompatiblePtr` time above 1 ms per frame
2. The trace shows 0 induced background collections from `RenderTargetBitmap`
3. UI-thread busy share is below the threshold set in `M0`, with the panel at fit and with the panel zoomed to 100%
4. No pipeline worker blocks on the dispatcher: 0 `SynchronizationContext.Send` waits per frame in the trace
5. At 100% zoom, an off-screen rendered buffer comparison shows the viewport's rendered 8-bit pixels equal the same region of the stretched full-resolution reference render, pixel for pixel, on a mono and on a color frame (avoiding DPI scaling or color-management variance in a window screenshot)
6. The panel holds no full-resolution bitmap, and the UI thread converts none
7. A manual check confirms zoom, pan, pixel peeper, aberration inspector, Bahtinov analyzer, crosshair, star overlays and sub-sample selection on mono and color frames
8. The removal list records `IImageControlVM.Image`, `IImageControlVM.RenderedImage`, `Thumbnail.ThumbnailImage` and the changed `SetImage` members (`IImagingMediator.SetImage` and `IImagingVM.SetImage`)

## What changes for plugins

Three panel and thumbnail surfaces change:

- **`IImageControlVM.Image` and `RenderedImage`**: the public `BitmapSource` (`NINA.Equipment/Interfaces/ViewModel/IImageControlVM.cs:42`) and `IRenderedImage` properties are removed (decision D17 in [decision-log](../03-decisions/decision-log.md)). The panel has no full-resolution bitmap to return
- **`IImagingMediator.SetImage(BitmapSource)` and `IImagingVM.SetImage(BitmapSource)`**: hand the panel a finished image without a frame behind it. The replacement takes a core image buffer (decision D26); a plugin with a `BitmapSource` converts it with the reverse helper in [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md)
- **`Thumbnail.ThumbnailImage`**: thumbnails carry a core preview buffer and convert to `BitmapSource` in the WPF view layer

After `M5` the pipeline still creates one full-resolution bitmap per frame off the UI thread, for the event arguments that expose it. [m6-event-fan-out-and-neutral-contracts](m6-event-fan-out-and-neutral-contracts.md) deletes those members and the bitmap with them.

## Risks specific to this milestone

Four risks need attention:

- **Visual quality**: block averaging followed by WPF scaling can look different from today's high-quality scaling of the full image; compare screenshots on star fields and on flats
- **Interaction latency**: zoom and pan must feel immediate; the scaled placeholder and the pan margin exist for that, and render time per request is a benchmark
- **Seams**: a region debayered alone must equal the same region of a fully debayered frame; gate 5 checks it
- **High-DPI panels**: a 4K panel at 200% scaling needs a larger output; the size rule uses device pixels for that reason
