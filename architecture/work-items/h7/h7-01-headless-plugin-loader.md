---
title: "H7-01: Headless plugin loader"
tags:
  - work-item
  - h7
area: work-items
status: active
contentType: Reference
---

# H7-01: Headless plugin loader

Work item of milestone `H7` in [h7-work-items](h7-work-items.md), from the deliverables of [h7-plugin-system](../../headless-core/04-milestones/h7-plugin-system.md). Roadmap entry V53a in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `NINA.Plugin` on `net10.0`: no resource merge, no direct NTFS call, paths from the path service

## Complete when

1. `NINA.Plugin` targets `net10.0`, and no headless assembly of [target-package-layout](../../headless-core/03-target-design/target-package-layout.md) has a Windows target
2. A plugin with a minimum application version below 4.0.0 is rejected with a clear message

## Does not count as complete

- A resource merge guarded by a null check on the application object

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
