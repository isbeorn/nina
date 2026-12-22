---
title: "M4-04: Presentation hand-off"
tags:
  - work-item
  - m4
area: work-items
status: active
contentType: Reference
---

# M4-04: Presentation hand-off

Work item of milestone `M4` in [m4-work-items](m4-work-items.md), from the deliverables of [m4-frame-pipeline-and-save-decoupling](../../image-pipeline/05-milestones/m4-frame-pipeline-and-save-decoupling.md). Roadmap entry V26 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The service hands the analyzed frame to the panel after notification; the bitmap is created on a pool thread and assigned with one dispatcher post

## Complete when

1. A trace shows the bitmap creation off the UI thread and one dispatcher post per frame
2. A trace shows no pipeline worker that waits on the dispatcher

## Does not count as complete

- A synchronous dispatcher call from a pipeline worker

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
