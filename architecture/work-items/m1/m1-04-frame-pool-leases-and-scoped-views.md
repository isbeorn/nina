---
title: "M1-04: Frame pool, leases and scoped views"
tags:
  - work-item
  - m1
area: work-items
status: active
contentType: Reference
---

# M1-04: Frame pool, leases and scoped views

Work item of milestone `M1` in [m1-work-items](m1-work-items.md), from the deliverables of [m1-pixel-core-assembly-and-primitives](../../image-pipeline/05-milestones/m1-pixel-core-assembly-and-primitives.md). Roadmap entry V08 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The frame pool with a writable rent that `Freeze` turns into a read-only lease, rent by layout, return on the last release, a bound and a trim call
- The counted lease, the scoped view, the count of leases collected without a release, and the test build option that fills a released buffer

## Complete when

1. Lease tests pass: a buffer returns to the pool after its last release and not before, a second release does nothing, and a rent after warm-up allocates no frame-sized memory
2. Misuse tests pass: a read through a view after its scope ended throws, a new lease on an expired view fails, a write after `Freeze` is not possible, and a lease collected without a release is reported through the leak callback with the label of its holder
3. A test build fills a released buffer with the fixed pattern, and a test reads the pattern

## Does not count as complete

- A scoped view that returns stale data after its scope ended
- Misuse tests that are ignored or run by hand only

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
