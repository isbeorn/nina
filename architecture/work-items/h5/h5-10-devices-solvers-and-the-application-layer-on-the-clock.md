---
title: "H5-10: Devices, solvers and the application layer on the clock"
tags:
  - work-item
  - h5
area: work-items
status: active
contentType: Reference
---

# H5-10: Devices, solvers and the application layer on the clock

Work item of milestone `H5` in [h5-work-items](h5-work-items.md), from the deliverables of [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md). Roadmap entry V67 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `NINA.Equipment` with its simulators and the poller, `NINA.Image`, `NINA.MGEN`, `NINA.PlateSolving` and `NINA.Application` take time, waits and timers from the clock, as designed in [replaceable-clock](../../headless-core/03-target-design/replaceable-clock.md)

## Complete when

1. The analyzer rule is an error in the 5 projects
2. A simulated exposure of 300 seconds ends in under 10 seconds with a clock that runs 60 times faster, and its image header has the simulated time
3. Every use of real time that is left has its reason next to it, and the list is in the record

## Does not count as complete

- A simulator that skips its waits instead of taking them from the clock
- A limit for real work that follows the simulated time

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
