---
title: "C3-07: Thread documented per callback"
tags:
  - work-item
  - c3
area: work-items
status: active
contentType: Reference
---

# C3-07: Thread documented per callback

Work item of workstream `C3` in [c3-work-items](c3-work-items.md), done in milestone `H7`, see [h7-plugin-system](../../headless-core/04-milestones/h7-plugin-system.md). Roadmap entry V57 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Every callback and event that a plugin receives names its thread in the contract documentation and in the guide; callbacks arrive on a background thread (decision CD26)

## Complete when

1. The list of plugin-facing callbacks is recorded, and each names its thread
2. A fixture asserts that image events and device consumers do not run on the UI thread

## Does not count as complete

- A callback documented as any thread that is raised through the dispatcher

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
