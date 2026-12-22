---
title: "M2-04: The built-in detector binding"
tags:
  - work-item
  - m2
area: work-items
status: active
contentType: Reference
---

# M2-04: The built-in detector binding

Work item of milestone `M2` in [m2-work-items](m2-work-items.md), from the deliverables of [m2-star-detection-in-the-pixel-core](../../image-pipeline/05-milestones/m2-star-detection-in-the-pixel-core.md). Roadmap entry V21 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The class in `NINA.Image` that implements the contract for NINA v2 and maps profile settings to core parameters and core results to contract results

## Complete when

1. A test shows for each detection setting of the profile the core parameter it reaches, or records that the setting has no use
2. The default detector of a new profile resolves to this class

## Does not count as complete

- A profile setting that is read and has no effect, without a record

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
