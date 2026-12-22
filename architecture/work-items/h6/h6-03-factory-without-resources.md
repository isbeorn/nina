---
title: "H6-03: Factory without resources"
tags:
  - work-item
  - h6
area: work-items
status: active
contentType: Reference
---

# H6-03: Factory without resources

Work item of milestone `H6` in [h6-work-items](h6-work-items.md), from the deliverables of [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md). Roadmap entry V47 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `SequencerFactory` builds its lists without an application object

## Complete when

1. A test in the headless suite builds the factory lists
2. A search of `NINA.Sequencer` finds no resource lookup

## Does not count as complete

- A lookup guarded by a null check on the application object

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
