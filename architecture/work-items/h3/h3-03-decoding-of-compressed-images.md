---
title: "H3-03: Decoding of compressed images"
tags:
  - work-item
  - h3
area: work-items
status: active
contentType: Reference
---

# H3-03: Decoding of compressed images

Work item of milestone `H3` in [h3-work-items](h3-work-items.md), from the deliverables of [h3-image-library](../../headless-core/04-milestones/h3-image-library.md). Roadmap entry V36 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- 16-bit TIFF read/write (Uncompressed, LZW and ZIP with embedded FITS header cards in `ImageDescription`), 16-bit PNG, JPEG and GIF codecs run without WPF using `Magick.NET-Q16` (Apache 2.0, revised decision HD31)

## Complete when

1. Tests on Linux read and write 16-bit grayscale TIFFs with FITS metadata tags and decode 16-bit PNG, JPEG and GIF inputs to the expected pixel values
2. `Magick.NET-Q16` (Apache 2.0) is referenced, and the license files list it (no GPL or split-license dependency)

## Does not count as complete

- A decoder that runs on Windows only behind an interface

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
