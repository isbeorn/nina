---
title: "C3-06: Hung instruction and watchdog"
tags:
  - work-item
  - c3
area: work-items
status: active
contentType: Reference
---

# C3-06: Hung instruction and watchdog

Work item of workstream `C3` in [c3-work-items](c3-work-items.md), done in milestone `H6`, see [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md). Roadmap entry V49 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- An instruction that ignores cancellation follows its error behavior (decision CD8), and a cancel followed by a start leaves one watchdog

## Complete when

1. A test with an instruction that ignores cancellation ends as its error behavior says, after the limit
2. A test shows one watchdog after a cancel and a start

## Does not count as complete

- A hung instruction that is abandoned without a failure entry

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
