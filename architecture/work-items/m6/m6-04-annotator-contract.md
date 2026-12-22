---
title: "M6-04: Annotator contract"
tags:
  - work-item
  - m6
area: work-items
status: active
contentType: Reference
---

# M6-04: Annotator contract

Work item of milestone `M6` in [m6-work-items](m6-work-items.md), from the deliverables of [m6-event-fan-out-and-neutral-contracts](../../image-pipeline/05-milestones/m6-event-fan-out-and-neutral-contracts.md). Roadmap entry V31 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- An annotator that draws detection results onto a core image buffer replaces `IStarAnnotator.GetAnnotatedImage`

## Complete when

1. No signature of the annotator contract references `BitmapSource`
2. A test selects the fixture annotator through the selector of the profile

## Does not count as complete

- The old member kept next to the new contract

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
