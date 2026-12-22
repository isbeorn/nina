---
title: "H4-03: Setup dialogs through the dialog seam"
tags:
  - work-item
  - h4
area: work-items
status: active
contentType: Reference
---

# H4-03: Setup dialogs through the dialog seam

Work item of milestone `H4` in [h4-work-items](h4-work-items.md), from the deliverables of [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md). Roadmap entry V38a in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The device classes that stay in the headless package open their setup through the dialog seam

## Complete when

1. A search of `NINA.Equipment` finds no window type
2. The setup of each such device opens in the WPF application, shown by the UI smoke suite of [ui-smoke-tests](../../headless-core/03-target-design/ui-smoke-tests.md), and by a recorded manual check for what the suite has no flow for

## Does not count as complete

- A setup that is silently missing in the WPF application

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
