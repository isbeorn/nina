---
title: "C3-03: Async device interfaces"
tags:
  - work-item
  - c3
area: work-items
status: active
contentType: Reference
---

# C3-03: Async device interfaces

Work item of workstream `C3` in [c3-work-items](c3-work-items.md), done in milestone `H4`, see [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md). Roadmap entry V32a in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The connection owner, its states, the snapshot, the worker with its command lane and the rules for device interfaces, as designed in [device-model](../../headless-core/03-target-design/device-model.md)
- The camera contract: every operation that waits for hardware returns a task and takes a cancellation token (decision CD23); the simulator, Alpaca, ASCOM and core plugin cameras follow

## Complete when

1. `ICamera` has no setter and no synchronous member that waits for hardware, checked against the member table of [device-model](../../headless-core/03-target-design/device-model.md)
2. A cancel test passes per operation of the simulator camera
3. Tests show each state change of [device-model](../../headless-core/03-target-design/device-model.md) that needs no time limit and no stop lane
4. The solution builds and the Windows suite passes with every core plugin camera on the new contract
5. The camera contract, its info and its events name the device (decision HD33)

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
5. none
