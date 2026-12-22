---
title: "H3-02: File formats on Linux"
tags:
  - work-item
  - h3
area: work-items
status: active
contentType: Reference
---

# H3-02: File formats on Linux

Work item of milestone `H3` in [h3-work-items](h3-work-items.md), from the deliverables of [h3-image-library](../../headless-core/04-milestones/h3-image-library.md). Roadmap entry V36 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- FITS, XISF and TIFF writers and readers on both systems; CFITSIO and LibRaw resolve through the native loader

## Complete when

1. A saved FITS file has the same bytes on Windows and on Linux for the same input, apart from header values that record the system
2. Files written on one system load on the other, for each of the 3 formats
3. CFITSIO and LibRaw load through the native loader in the Linux job

## Does not count as complete

- A format test that is skipped on Linux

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
