---
title: "HP-05: First core plugin as the pilot"
tags:
  - work-item
  - hp
area: work-items
status: active
contentType: Reference
---

# HP-05: First core plugin as the pilot

Work item of the core driver plugin prework in [hp-work-items](hp-work-items.md), from the deliverables of [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md). Roadmap entry P15 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- One family with its driver classes, SDK wrappers, native binaries, build step, installer change and license entries in its own plugin project
- Its device views move with it and register under the device view slots (decision HD28)

## Complete when

1. A fresh installation without network access offers the devices of the family
2. A tester confirms connect, expose and disconnect, recorded with device and build
3. The settings view of the family's devices appears as before

## Does not count as complete

- Driver classes left in `NINA.Equipment` and called from the plugin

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
