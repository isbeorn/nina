---
title: "M3-03: Rendering into core buffers"
tags:
  - work-item
  - m3
area: work-items
status: active
contentType: Reference
---

# M3-03: Rendering into core buffers

Work item of milestone `M3` in [m3-work-items](m3-work-items.md), from the deliverables of [m3-array-native-render-stretch-and-debayer](../../image-pipeline/05-milestones/m3-array-native-render-stretch-and-debayer.md). Roadmap entry V23 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The render operation with frame, stretch parameters and debayer options in and a core image buffer out
- One conversion to the panel's bitmap in the WPF layer, through the first version of the conversion helper

## Complete when

1. A trace shows one full-resolution bitmap allocation per frame and no GDI+ bitmap
2. The host calls the core modules only for statistics, stretch and debayer
3. The conversion helper has tests for 8-bit and 16-bit buffers with 1 and 3 channels

## Does not count as complete

- A second render path kept for one caller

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
