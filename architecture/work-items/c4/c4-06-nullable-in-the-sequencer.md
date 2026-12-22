---
title: "C4-06: Nullable in the sequencer"
tags:
  - work-item
  - c4
area: work-items
status: active
contentType: Reference
---

# C4-06: Nullable in the sequencer

Work item of workstream `C4` in [c4-work-items](c4-work-items.md), done in milestone `H6`, see [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md). Roadmap entry V52 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `NINA.Sequencer` and `NINA.Sequencer.WPF` turn the feature on

## Complete when

1. Both projects build with nullable warnings as errors
2. The round trip of sequence files still passes
3. The count of `!` operators and of disabled regions is reported, and each disabled region has a reason

## Does not count as complete

- A stored member declared non-null that an old sequence file leaves empty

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
