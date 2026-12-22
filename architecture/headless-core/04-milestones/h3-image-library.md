---
title: "H3: NINA.Image and NINA.MGEN become platform-neutral"
tags:
  - milestones
  - h3
  - image
area: milestones
status: active
contentType: How-to
---

# H3: NINA.Image and NINA.MGEN become platform-neutral

H3 switches `NINA.Image` and `NINA.MGEN` to `net10.0` and removes GDI+ from both. Most of the work for `NINA.Image` belongs to the image pipeline plan, which removes bitmaps and Accord from the image contracts. H3 is the point where that result is locked in by the target framework, and it handles what the image pipeline plan does not cover. Its work items, with the checks that complete each one, are tracked in [h3-work-items](../../work-items/h3/h3-work-items.md).

## Goal

The image library and the MGEN protocol library compile and pass their tests on Linux, including reading and writing image files.

## Entry criteria

Two criteria:

- **H2 is done**
- **The image contracts are bitmap-free**: the image pipeline plan has replaced every member of `NINA.Image` that needs WPF, GDI+ or Accord types; that is [m6-event-fan-out-and-neutral-contracts](../../image-pipeline/05-milestones/m6-event-fan-out-and-neutral-contracts.md) of the image pipeline plan, with the last Accord callers gone in [m7-accord-imaging-fork-removal](../../image-pipeline/05-milestones/m7-accord-imaging-fork-removal.md)

## Deliverables

Five deliverables:

- **`NINA.Image` on `net10.0`**: no `UseWPF`, no `System.Drawing.Common`, no Accord reference
- **File formats and compressed images on Linux**: FITS and XISF writers and readers run on both systems with CFITSIO and LibRaw through the native loader; `Magick.NET-Q16` (Apache 2.0, decision HD31) handles 16-bit grayscale TIFF read and write (Uncompressed, LZW and ZIP compression with `ImageDescription` and `Title` FITS header tags), 16-bit PNG, JPEG and GIF without WPF, see [neutral-value-types](../03-target-design/neutral-value-types.md)
- **`NINA.MGEN` on `net10.0` without GDI+**: retargeted from `netstandard2.0` to `net10.0` so display buffers and LED state use `NINA.PixelCore` and `NINA.Core` neutral types
- **Remaining WPF helpers**: any bitmap conversion that views still need lives in `NINA.WPF.Base`
- **Sensor temperature of raw files**: the decision that replaces the bundled Windows ExifTool, see [platform-services-and-native-libraries](../03-target-design/platform-services-and-native-libraries.md)

## Exit gates

H3 is done when 5 things hold:

- **Target**: `NINA.Image` and `NINA.MGEN` target `net10.0`, and the dependency report shows 0 for both projects
- **File equality**: a saved FITS file has the same bytes on Windows and Linux for the same input, apart from header values that record the system
- **Round trip**: FITS, XISF and 16-bit TIFF files written on one system load on the other
- **MGEN tests**: the 25 test files for the protocol pass on Linux
- **Performance gates of the image pipeline plan still hold** on Windows

## Risks

- **Schedule coupling**: H3 cannot finish before the image pipeline's contract work; H4 can start its provider work meanwhile, see [headless-roadmap](headless-roadmap.md)
- **Library license tracking**: `Magick.NET-Q16` (decision HD31) is a new dependency whose Apache 2.0 license entries must stay synchronized in `NINA/View/About/ThirdPartyLicensesView.xaml` and `NINA/3rd-party-licenses.txt`
- **TIFF tag parity**: 16-bit TIFF writes via `Magick.NET-Q16` must preserve `ImageDescription` and `Title` FITS header tags and Uncompressed, LZW and ZIP modes across both platforms
