---
title: "H8-06: Final scans of the headless boundary"
tags:
  - work-item
  - h8
area: work-items
status: active
contentType: Reference
---

# H8-06: Final scans of the headless boundary

Work item of milestone `H8` in [h8-work-items](h8-work-items.md), from the deliverables of [h8-release-gate](../../headless-core/04-milestones/h8-release-gate.md). Roadmap entry V60 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The dependency report, the analyzers and the scan for transition code on the release commit

## Complete when

1. No assembly inside the boundary has a Windows target, and the dependency report shows 0 for each
2. The scan finds no adapter and no fallback for a 3.x contract in the headless packages
3. The upgrade test with the way back to 3.x and the round trip of sequence files pass

## Does not count as complete

- An analyzer suppression without a reason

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
