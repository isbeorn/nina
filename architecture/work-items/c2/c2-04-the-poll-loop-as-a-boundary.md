---
title: "C2-04: The poll loop as a boundary"
tags:
  - work-item
  - c2
area: work-items
status: active
contentType: Reference
---

# C2-04: The poll loop as a boundary

Work item of workstream `C2` in [c2-work-items](c2-work-items.md), done in milestone `H4`, see [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md). Roadmap entry V33 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- A device read that fails or does not return sets the state "not responding" and does not end the loop

## Complete when

1. A test with a read that throws shows the state, one log entry per change of state and a loop that continues
2. A test with a read that never returns shows the same after the time limit

## Does not count as complete

- An empty `catch` in the loop

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
