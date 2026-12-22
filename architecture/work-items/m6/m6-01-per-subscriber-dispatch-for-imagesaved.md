---
title: "M6-01: Per-subscriber dispatch for ImageSaved"
tags:
  - work-item
  - m6
area: work-items
status: active
contentType: Reference
---

# M6-01: Per-subscriber dispatch for ImageSaved

Work item of milestone `M6` in [m6-work-items](m6-work-items.md), from the deliverables of [m6-event-fan-out-and-neutral-contracts](../../image-pipeline/05-milestones/m6-event-fan-out-and-neutral-contracts.md). Roadmap entry V30 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- One bounded queue and one consumer per subscriber, a lease per queued event, exception handling per invocation and a defined shutdown
- The queue limit and the warning length, set from measured handler times and frame sizes

## Complete when

1. A test with 2 subscribers, one slow, shows in-order delivery to each and no delay for the fast one
2. A test shows that every saved frame reaches every subscriber under the limit, also when another subscriber throws
3. A test with a subscriber past the limit shows the dropped event in the log and as a notification
4. The lease test passes: a queued event keeps its buffer out of the pool, and a delivered or dropped event returns it
5. A shutdown test shows pending events delivered or abandoned after the timeout

## Does not count as complete

- One queue shared by all subscribers
- A drop without a log entry and a notification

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
5. none
