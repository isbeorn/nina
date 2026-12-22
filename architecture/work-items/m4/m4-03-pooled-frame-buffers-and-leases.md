---
title: "M4-03: Pooled frame buffers and leases"
tags:
  - work-item
  - m4
area: work-items
status: active
contentType: Reference
---

# M4-03: Pooled frame buffers and leases

Work item of milestone `M4` in [m4-work-items](m4-work-items.md), from the deliverables of [m4-frame-pipeline-and-save-decoupling](../../image-pipeline/05-milestones/m4-frame-pipeline-and-save-decoupling.md). Roadmap entry V26 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The pool instance of the service, a lease per host holder, the frame access contract, the handler scope, the driver paths that rent their buffer and the warning for a holder past the set number of leases

## Complete when

1. A capture with the simulator in random mode shows no frame-sized allocation per exposure after warm-up
2. The leak test passes: after 300 frames and a disconnect every buffer was released or is held by a named holder, and the pool keeps no more than its bound
3. The misuse test passes: a read after the handler returned throws, and a holder past the warning number is named in the log
4. Each native camera family is recorded as converted after a check on hardware, or as running with unpooled leases

## Does not count as complete

- `IImageArray.FlatArray` still handing out the pooled array
- A camera family marked as converted without the check on hardware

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
4. none
