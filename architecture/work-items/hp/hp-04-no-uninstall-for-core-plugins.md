---
title: "HP-04: No uninstall for core plugins"
tags:
  - work-item
  - hp
area: work-items
status: active
contentType: Reference
---

# HP-04: No uninstall for core plugins

Work item of the core driver plugin prework in [hp-work-items](hp-work-items.md), from the deliverables of [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md). Roadmap entry P13 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The plugin manager offers no uninstall for a core plugin, and a core plugin that fails to load is reported like any plugin

## Complete when

1. The plugin manager shows no uninstall for a core plugin
2. Removing a repository update restores the bundled version
3. A test with a core plugin that fails to load shows the notification, the log entry and the failed entry in the list

## Does not count as complete

- A failed core plugin that stops the start of the application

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
