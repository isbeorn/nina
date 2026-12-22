---
title: "M4-05: Block-wise FITS writer"
tags:
  - work-item
  - m4
area: work-items
status: active
contentType: Reference
---

# M4-05: Block-wise FITS writer

Work item of milestone `M4` in [m4-work-items](m4-work-items.md), from the deliverables of [m4-frame-pipeline-and-save-decoupling](../../image-pipeline/05-milestones/m4-frame-pipeline-and-save-decoupling.md). Roadmap entry V27 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The block conversion replaces the per-byte loop and the padding loops in `FITSData.Write`; the old writer stays in the test project as the reference

## Complete when

1. Files from the new writer have the same SHA-256 hashes as files from the old writer on the whole reference set
2. The old writer exists in the test project only
3. A benchmark of both writers is recorded

## Does not count as complete

- A hash comparison on one frame size or one bit depth only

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
