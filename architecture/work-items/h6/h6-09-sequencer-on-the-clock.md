---
title: "H6-09: Sequencer on the clock"
tags:
  - work-item
  - h6
area: work-items
status: active
contentType: Reference
---

# H6-09: Sequencer on the clock

Work item of milestone `H6` in [h6-work-items](h6-work-items.md), from the deliverables of [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md). Roadmap entry V68 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The engine, conditions, triggers, instructions and date providers take time and waits from the clock, and `ICustomDateTime` is removed, as designed in [replaceable-clock](../../headless-core/03-target-design/replaceable-clock.md)

## Complete when

1. The analyzer rule is an error in `NINA.Sequencer`, and a search finds no `ICustomDateTime` in the solution
2. A test shows that a cloned entity, and an entity loaded from a file, use the clock of their sequence
3. A stored sequence that waits for dusk, runs a condition with an end time and waits for dawn runs to its end with an accelerated clock
4. A sequence that contains the date provider named `TimeProvider` loads and saves with the same type name

## Does not count as complete

- An entity that falls back to the system clock without a log entry after it was loaded or cloned
- A sequence shortened for the test in place of the accelerated clock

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
4. none
