---
title: "C3-09: Async contracts for mount, dome, rotator, guider and safety monitor"
tags:
  - work-item
  - c3
area: work-items
status: active
contentType: Reference
---

# C3-09: Async contracts for mount, dome, rotator, guider and safety monitor

Work item of workstream `C3` in [c3-work-items](c3-work-items.md), done in milestone `H4`, see [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md). Roadmap entry V32b in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The 5 device kinds on the rules of [device-model](../../headless-core/03-target-design/device-model.md), with their simulators, drivers and callers (decisions CD19 and CD23)

## Complete when

1. The 5 interfaces have no setter and no synchronous member that waits for hardware
2. A slew, a dome turn and a rotator move are a start command and polls, shown by a test with the simulators
3. A cancel test passes per simulator operation
4. A roof, shutter or park state that reads back wrong fails the operation in a test

## Does not count as complete

- A task that wraps a blocking call on a pool thread, outside the worker per device
- A token that is accepted and not passed on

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
