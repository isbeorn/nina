---
title: "M7-02: Bahtinov analysis on the core"
tags:
  - work-item
  - m7
area: work-items
status: active
contentType: Reference
---

# M7-02: Bahtinov analysis on the core

Work item of milestone `M7` in [m7-work-items](m7-work-items.md), from the deliverables of [m7-accord-imaging-fork-removal](../../image-pipeline/05-milestones/m7-accord-imaging-fork-removal.md). Roadmap entry V24 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The analysis on a frame region with core modules, and a result with line geometry and focus error in core types
- The overlay is drawn in the WPF layer from that result

## Complete when

1. Real mask frames are stored, or named in a manifest with their hashes
2. Line angles and focus error are within the stated tolerance on the reference mask frames
3. `BahtinovImage` holds no bitmap

## Does not count as complete

- Reference values taken from the output of the new implementation alone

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
