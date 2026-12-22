---
title: "HP-10: Core plugin for ASCOM COM drivers"
tags:
  - work-item
  - hp
area: work-items
status: active
contentType: Reference
---

# HP-10: Core plugin for ASCOM COM drivers

Work item of the core driver plugin prework in [hp-work-items](hp-work-items.md), from the deliverables of [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md). Roadmap entry P20 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The COM factories, the driver list and the provider for every device kind, as separated in [hp-16-ascom-device-classes-separated-from-com](hp-16-ascom-device-classes-separated-from-com.md); the shared device classes and Alpaca stay in `NINA.Equipment`

## Complete when

1. ASCOM COM devices of every kind connect from the plugin on a test machine
2. `NINA.Equipment` has no COM reference for ASCOM

## Does not count as complete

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
