---
title: "H6-01: NINA.Sequencer.WPF takes the sequencer views"
tags:
  - work-item
  - h6
area: work-items
status: active
contentType: Reference
---

# H6-01: NINA.Sequencer.WPF takes the sequencer views

Work item of milestone `H6` in [h6-work-items](h6-work-items.md), from the deliverables of [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md). Roadmap entry V47 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The code files and XAML files of the sequencer views, the template dictionaries included, move to the assembly that plugin XAML names from then on (decision HD23)

## Complete when

1. `NINA.Sequencer` compiles without a WPF reference
2. Drag and drop, undo and redo, templates and the target list work, shown by the UI smoke suite of [ui-smoke-tests](../../headless-core/03-target-design/ui-smoke-tests.md), and by a recorded manual check for what the suite has no flow for
3. The XAML baseline records the assembly of each moved type that plugin XAML names

## Does not count as complete

- A view type left in `NINA.Sequencer` under a condition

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
