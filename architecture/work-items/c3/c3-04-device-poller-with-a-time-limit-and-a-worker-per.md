---
title: "C3-04: Device poller with a time limit and a worker per device"
tags:
  - work-item
  - c3
area: work-items
status: active
contentType: Reference
---

# C3-04: Device poller with a time limit and a worker per device

Work item of workstream `C3` in [c3-work-items](c3-work-items.md), done in milestone `H4`, see [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md). Roadmap entry V33 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The poller with async reads, a time limit per cycle and safe start and stop; consumers that run off the poll loop on a background thread; time limits and the handling of stop calls for the worker per device (decisions CD24 to CD26), as designed in [device-model](../../headless-core/03-target-design/device-model.md)

## Complete when

1. A test shows that a device read that never returns does not block disconnect
2. A test shows that a slow consumer does not delay the next poll
3. The families that do not use the worker, and the stop declaration of each family, are recorded with the reason
4. The 8 tests of [device-model](../../headless-core/03-target-design/device-model.md) pass; the concurrent case of test 2 applies only if a family declares it

## Does not count as complete

- A consumer that is called on the UI thread through the dispatcher by the poller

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
