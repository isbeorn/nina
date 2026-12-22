---
title: "HP-17: One source of updates for core plugins"
tags:
  - work-item
  - hp
area: work-items
status: active
contentType: Reference
---

# HP-17: One source of updates for core plugins

Work item of the core driver plugin prework on 3.x in [hp-work-items](hp-work-items.md), from the deliverables of [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md). Roadmap entry P27 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The plugin manager offers and installs a version of a core plugin only from the NINA plugin repository and only with a SHA256 checksum, as designed in [equipment-driver-packaging](../../headless-core/03-target-design/equipment-driver-packaging.md)

## Complete when

1. A test with a second repository that offers a higher version of a core plugin shows no update for it, in the update list, in "update all" and in the version history
2. A test with a wrong SHA256 checksum, and one with another checksum type, ends without an installation; the bundled version loads at the next start
3. Plugins that are not core plugins install from every repository as before, with every checksum type of today

## Does not count as complete

- A check that only hides the button and not the installation
- A list of core plugin identifiers that is kept by hand beside the bundled folder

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
