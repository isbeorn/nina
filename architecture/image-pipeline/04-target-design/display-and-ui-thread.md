---
title: How frames reach the screen without blocking the UI thread
tags:
  - target-design
  - display
  - wpf
  - ui-thread
area: target-design
status: active
contentType: Conceptual
---

# How frames reach the screen without blocking the UI thread

The image panel becomes a viewport: a pool thread renders what the panel shows from the frame array, at the resolution the panel needs. When the whole image fits, that is a downscaled preview proxy. When the user zooms in, it is the visible region at original resolution. The thumbnail derives from the proxy, and history updates are posted instead of awaited. The UI thread assigns finished, frozen objects and does no pixel work. This note is the design for cause 4 in [structural-causes](../02-current-state/structural-causes.md) and implements decision D17 in [decision-log](../03-decisions/decision-log.md).

## What the UI thread does per frame today

The baseline shows the UI thread busy for 63% of the trace window. Three per-frame activities account for it, see [where-frame-time-goes](../01-evidence/where-frame-time-goes.md):

| Activity | Per frame | Cause |
| --- | ---: | --- |
| Convert the 16-bit bitmap for drawing | 153 ms | The panel binds the full bitmap inside a `VisualBrush` (`NINA.WPF.Base/View/ImageView.xaml:213-221`) |
| Build the thumbnail | 119 ms | `RenderTargetBitmap` scaling of the full bitmap on the dispatcher (`NINA/ViewModel/ThumbnailVM.cs:93-98`) |
| Run blocking list inserts | 82 ms of worker wait | `SynchronizationContext.Send` per item (`NINA.Core/Utility/AsyncObservableCollection.cs:44`) |

## The preview proxy

The proxy is the image the panel displays when the frame fits the panel or is zoomed out. The pixel core builds it in one pass over the frame:

- **Downscale**: average blocks of samples by an integer factor
- **Stretch**: apply the same lookup table that the full-resolution stretch uses
- **Reduce**: write 8-bit `Bgr32` or `Pbgra32` output, the native Windows Presentation Foundation (WPF) composition format

On-screen star annotations render as UI viewport overlays in frame coordinates rather than being baked into the proxy bitmap (see [m5-display-proxy-and-ui-thread](../05-milestones/m5-display-proxy-and-ui-thread.md)). Optional off-screen pixel rasterization uses `Magick.NET-Q16` per revised decision HD31 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md).

The WPF layer converts the output buffer into a frozen `BitmapSource` for the panel. Using `Bgr32` or `Pbgra32` matches WPF's native MIL composition format and eliminates per-frame format conversions in `get_DUCECompatiblePtr`; M5 confirms this with a trace that shows no time in `get_DUCECompatiblePtr` above 1 ms per frame.

The proposed size rule caps the proxy width to 1x to 1.5x the panel's device-pixel width, with a fixed ceiling such as 2,048 to 3,200 pixels, so 1440p and 4K panels (1,564 device pixels wide and above) still downscale 26 MP frames instead of forcing factor 1. Zooming in triggers the region renderer below. On a 6252 x 4176 frame, factor 3 yields a 2084 x 1392 `Bgr32` proxy (11.6 MB) and factor 2 yields 3126 x 2088 (26.1 MB), avoiding the 52 MB 16-bit bitmap and its per-frame UI-thread conversion.

## Zoom renders the visible region

A zoomed-in view never shows downscaled pixels. The panel asks the renderer for the region it shows, and the renderer reads that region from the frame's samples.

The proxy and the zoomed view are one mechanism with different inputs. A render request has 3 parts:

- **Region**: the part of the frame that is visible, plus a margin for panning
- **Scale**: an integer downscale factor, 1 at and beyond 100% zoom
- **Stretch**: the lookup tables of the current frame

The output size depends on the panel, not on the camera. The scale is chosen so that the output stays within 1x to 1.5x the panel's device-pixel size (and under the proxy width ceiling) at every fit or zoomed-out level, while factor 1 applies at and beyond 100% zoom, so a 61 MP frame costs the same to show as a 6.5 MP frame.

Four behaviors follow from this:

- **Zoom and pan**: the panel scales the image it has for immediate feedback and requests a new render; the result replaces it when ready. Inside the margin, panning needs no new render
- **A new frame while zoomed in**: the pipeline renders the same region from the new frame. A user who inspects a corner during a sequence sees that corner update at original resolution
- **Color frames**: the renderer debayers the requested region only, aligned to the mosaic pattern
- **Beyond 100%**: the panel magnifies the original pixels; the scaling mode for magnification is set in M5

The image view today scales one full-size bitmap inside a scroll viewer (`NINA.WPF.Base/View/ImageView.xaml.cs:213-236`). The viewport replaces that for the imaging panel. Plugin views that hand the view a finished bitmap keep the bitmap input. The flat wizard binds the image of the imaging panel (`NINA/View/FlatWizard/FlatWizardView.xaml:411`), which has no full bitmap any more, so it moves to the viewport too.

## Pixel peeping and inspection features

The other features that need original pixels read them from the frame as well:

| Feature | Source in the target design |
| --- | --- |
| Pixel peeper | A small region read from the frame array and stretched |
| Aberration inspector | Regions rendered from the frame; M5 confirms against the current implementation |
| Bahtinov analyzer | A region of the frame, analyzed in the pixel core |
| Sub-sample rectangle and crosshair | Frame coordinates, transformed by the viewport |

The panel holds a lease on the frame on screen, so any of these can run later for it. The lease is released when another frame replaces it or the panel closes, see [memory-and-buffer-ownership](memory-and-buffer-ownership.md).

## Thumbnails

The thumbnail is 100 pixels wide (`ThumbnailVM.cs:96`). The target path builds it on a pool thread by downscaling the proxy, freezes it and posts one action to the dispatcher that adds the finished `Thumbnail` object to the collection.

This removes `RenderTargetBitmap` from the per-frame path. In the baseline that class caused 169 of the 210 induced background collections, see [allocation-gc-and-heap-findings](../01-evidence/allocation-gc-and-heap-findings.md).

The thumbnail reads the preview buffer from the `ImageSaved` event arguments, see [events-and-plugin-fan-out](events-and-plugin-fan-out.md). The full bitmap that those arguments hold in 3.x does not exist in version 4.

## History and statistics updates

`ImageHistoryVM.AppendImageProperties` inserts into 2 collections per frame, and each insert blocks its thread until the UI thread runs it (`NINA/ViewModel/ImageHistory/ImageHistoryVM.cs:284-292`). The target path posts one action per frame that performs both inserts and returns immediately.

`AsyncObservableCollection` is a public type in `NINA.Core`, so its blocking behavior stays for other callers. The change is local to the history view model.

The history lists have no upper bound. The baseline shows 35 KB of growth per frame across all history records. A cap is out of scope for this redesign and tracked as a separate issue.

## What the UI thread does per frame in the target design

Three assignments remain on the dispatcher, each with a finished object:

1. Set the panel's image to the frozen render of the current viewport
2. Add one `Thumbnail` to the strip
3. Add one point to each history collection

The gate for M5 is the UI-thread busy share from the same trace method as the baseline. The threshold is set in M0, once the plugin-free capture shows NINA's own share.

## What changes for plugin user interfaces

Plugins that show images bind their own controls to `BitmapSource` values. In 3.x they receive those values from `IRenderedImage.Image`, `ImageSavedEventArgs.Image` and `IImageControlVM.Image`. Version 4 removes all three (decisions D17 and D21 in [decision-log](../03-decisions/decision-log.md)).

A plugin view gets its image in 2 steps: it reads the preview buffer or calls the render operation, then converts the buffer with the helpers in [plugin-compatibility-rules](plugin-compatibility-rules.md). The `ImageView` control keeps accepting a finished `BitmapSource`, because it is a WPF control and not a pipeline contract.
