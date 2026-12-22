---
title: "H4-01: NINA.Equipment on net10.0"
tags:
  - work-item
  - h4
area: work-items
status: active
contentType: Reference
---

# H4-01: NINA.Equipment on net10.0

Work item of milestone `H4` in [h4-work-items](h4-work-items.md), from the deliverables of [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md). Roadmap entry V38b in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Contracts, Alpaca, network and serial devices and the simulators in a project without a Windows dependency

## Complete when

1. `NINA.Equipment` targets `net10.0`, and the dependency report shows 0 for it
2. A metadata scan finds no vendor SDK type named by an assembly inside the headless boundary
3. The WPF application lists the same devices as the last 3.x build on a test machine with the same hardware and drivers

## Does not count as complete

- A vendor type reached through reflection or a string type name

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
