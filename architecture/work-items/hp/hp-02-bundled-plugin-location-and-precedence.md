---
title: "HP-02: Bundled plugin location and precedence"
tags:
  - work-item
  - hp
area: work-items
status: active
contentType: Reference
---

# HP-02: Bundled plugin location and precedence

Work item of the core driver plugin prework in [hp-work-items](hp-work-items.md), from the deliverables of [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md). Roadmap entry P13 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- A folder in the installation directory that the loader reads in addition to the user plugin folder, and the rule that the higher version loads

## Complete when

1. A test plugin loads from the bundled folder
2. A higher version in the user folder replaces the bundled one, and removing it restores the bundled one

## Does not count as complete

- A copy of the bundled plugins into the user folder at start

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
