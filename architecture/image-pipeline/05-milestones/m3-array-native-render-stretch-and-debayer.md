---
title: "Milestone 3: array-native render, stretch and debayer"
tags:
  - milestones
  - m3
  - memory
  - rendering
area: milestones
status: active
contentType: Reference
---

# Milestone 3: array-native render, stretch and debayer

Milestone 3 removes the bitmap as a working format. Statistics, stretch and debayer run on arrays in the pixel core, the Accord-derived stretch and debayer classes are deleted and the forced garbage collection after each frame is removed behind a memory gate. One full-resolution bitmap per frame remains, the one the image panel shows, until `M5` and `M6` remove it. Its work items, with the checks that complete each one, are tracked in [m3-work-items](../../work-items/m3/m3-work-items.md).

## Goal and entry criteria

After `M3`, preparing a frame without star annotation creates no GDI+ object, calls no Accord filter and creates one full-resolution bitmap instead of 5 full-frame copies. Two entry criteria apply:

1. [m2-star-detection-in-the-pixel-core](m2-star-detection-in-the-pixel-core.md) is complete, so no detector reads a rendered image
2. Decision D12 in [decision-log](../03-decisions/decision-log.md) defines the removal of the forced collection

## Deliverables

### Stretch on arrays

Replace the GDI+ round trip in `ImageUtility.Stretch` with the core's table application:

- **Mono**: one table, applied from frame samples to a core image buffer; verified by exact stretch table and sample hash equality against the `M0` mono reference
- **Color, linked and unlinked**: one or three tables on the debayered planes; verified against `M0` reference frames within documented pixel and statistical tolerances rather than bit-for-bit hash equality against `BayerFilter16bpp`
- **Deleted**: `ColorRemappingGeneral` and the `ImageUtility` members that take or return `Bitmap` or `BitmapSource` for stretching

### Debayer on arrays

Replace the bitmap-based `BayerFilter16bpp` path in `ImageUtility.Debayer` with the core's debayer, writing color and luminance planes directly:

- **Outputs**: the `LRGBArrays` content and a color image as a core buffer
- **Options**: `saveColorChannels`, `saveLumChannel` and all 8 layouts
- **Deleted**: `BayerFilter16bpp`

### Rendering into core buffers

Change the render chain so that its result is a core image buffer:

- **Render operation**: frame, stretch parameters and debayer options in; a core image buffer out
- **The panel's bitmap**: one conversion from that buffer in the WPF layer, created once per frame as today
- **Conversion helper**: the first version of the helper in [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md), used by the host first
- **`IRenderedImage`**: the type and its bitmap member stay until `M6` deletes them, because the panel and the event arguments still read them; `M3` changes how the bitmap is produced, not who reads it

### Statistics and table pooling

Move `ImageStatistics.Create` onto the core's statistics module and rent the histogram and stretch tables from the scratch pool. The integer `IImageStatistics` values and the histogram stay equal; floating-point values stay within the tolerance stated in `M1`.

### Remove the forced collection

Delete `GC.Collect()` at `NINA/ViewModel/ImageControlVM.cs:658` as the last change of the milestone, after the copies are gone. [memory-and-buffer-ownership](../04-target-design/memory-and-buffer-ownership.md) defines the gate.

## Exit gates

`M3` is complete when all 6 statements hold:

1. The host calls only the core modules for statistics, stretch and debayer, and their reference tests from `M1` pass (exact hashes for mono stretch; documented pixel and statistical tolerances for color stretch after the new debayer)
2. `IImageStatistics` values match the stored references on the reference frames
3. A 300-frame trace shows 0 garbage collections with reason `Induced` from pipeline code
4. Peak private bytes over 300 frames do not exceed the `M0` baseline
5. The trace shows one full-resolution bitmap allocation per frame and no GDI+ bitmap, with star annotation off; the annotator follows in `M7` and `M6`
6. The solution contains no `ColorRemappingGeneral` and no `BayerFilter16bpp`, and the removal list records both

## What changes for plugins

Two public classes and the bitmap-typed stretch and debayer helpers leave. A plugin that stretched or debayered through them calls the pixel core instead. The entries go to the removal list in [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md).

## Risks specific to this milestone

Three risks need attention:

- **Memory gate failure**: if peak private bytes rise without the forced collection, trace the remaining native allocation and repeat; the call has no path to stay on
- **A color image that looks different**: the core debayer is a new implementation; compare against the stored regression reference and on real one-shot-color frames
- **Thread affinity**: the panel's bitmap is created on a pool thread and must be frozen before the UI thread reads it
