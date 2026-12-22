---
title: "M4-02: Entry points designed for the service"
tags:
  - work-item
  - m4
area: work-items
status: active
contentType: Reference
---

# M4-02: Entry points designed for the service

Work item of milestone `M4` in [m4-work-items](m4-work-items.md), from the deliverables of [m4-frame-pipeline-and-save-decoupling](../../image-pipeline/05-milestones/m4-frame-pipeline-and-save-decoupling.md). Roadmap entry V26 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Prepare, the save request and the reviewed `PrepareImageParameters`
- The old members that [m4-frame-pipeline-and-save-decoupling](../../image-pipeline/05-milestones/m4-frame-pipeline-and-save-decoupling.md) names are removed in the same change, and the 5 in-repo callers move: autofocus, plate solving, flats, the snapshot panel and the thumbnail reopen path

## Complete when

1. A search of the solution for each of these members returns nothing
2. The removal list records each removed entry point with its replacement
3. The tests of the 5 callers pass on the new entry points

## Does not count as complete

- An old member kept as a forwarder
- A caller that learns of the panel update through a side channel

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
