---
title: "HP-16: ASCOM device classes separated from COM"
tags:
  - work-item
  - hp
area: work-items
status: active
contentType: Reference
---

# HP-16: ASCOM device classes separated from COM

Work item of the core driver plugin prework in [hp-work-items](hp-work-items.md), from the deliverables of [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md). Roadmap entry P25 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The ASCOM device classes get their connection from a factory; the COM and the Alpaca implementation are separate, as described in [equipment-driver-packaging](../../headless-core/03-target-design/equipment-driver-packaging.md)

## Complete when

1. A search for `ASCOM.Com` finds uses only in the folder that P20 moves
2. No device class tests whether its device is an Alpaca device to choose a type
3. An ASCOM COM device and an Alpaca device of every kind connect, operate and disconnect, on a test machine or with the ASCOM simulators

## Does not count as complete

- A copy of the device classes per connection type
- A device kind without a connect test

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
