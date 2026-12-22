---
title: "HP-03: Disabled state for core plugins"
tags:
  - work-item
  - hp
area: work-items
status: active
contentType: Reference
---

# HP-03: Disabled state for core plugins

Work item of the core driver plugin prework in [hp-work-items](hp-work-items.md), from the deliverables of [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md). Roadmap entry P13 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- A user can disable a core plugin; third-party plugins have no such switch (decision HD21)

## Complete when

1. A disabled core plugin is not loaded after a restart and offers no devices
2. Enabling it restores the devices, and an upgrade of NINA keeps the state
3. The plugin manager shows no disable switch for a third-party plugin

## Does not count as complete

- A disabled plugin that is loaded and hidden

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
