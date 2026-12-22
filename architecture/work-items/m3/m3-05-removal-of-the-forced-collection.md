---
title: "M3-05: Removal of the forced collection"
tags:
  - work-item
  - m3
area: work-items
status: active
contentType: Reference
---

# M3-05: Removal of the forced collection

Work item of milestone `M3` in [m3-work-items](m3-work-items.md), from the deliverables of [m3-array-native-render-stretch-and-debayer](../../image-pipeline/05-milestones/m3-array-native-render-stretch-and-debayer.md). Roadmap entry V23 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `GC.Collect()` in `ImageControlVM` is deleted as the last change of the milestone

## Complete when

1. A 300-frame trace shows 0 collections with reason `Induced` from pipeline code
2. Peak private bytes over 300 frames do not exceed the `M0` baseline
3. A search of the pipeline code for `GC.Collect` returns nothing

## Does not count as complete

- The collection moved to another place, or replaced by a memory pressure call or a compaction request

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
