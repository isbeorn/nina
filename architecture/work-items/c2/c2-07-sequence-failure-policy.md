---
title: "C2-07: Sequence failure policy"
tags:
  - work-item
  - c2
area: work-items
status: active
contentType: Reference
---

# C2-07: Sequence failure policy

Work item of workstream `C2` in [c2-work-items](c2-work-items.md), done in milestone `H6`, see [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md). Roadmap entry V49 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Error behavior for triggers with a default per trigger type, a failed condition that marks its container as failed, and the failure count and list on containers and the sequence (decisions CD20 to CD22)

## Complete when

1. Tests show each behavior: the trigger setting, the failed condition and the failure count with its list
2. A sequence with a stored trigger setting opens in 3.x without loss of the rest of the file

## Does not count as complete

- A failure that is counted and not shown

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
