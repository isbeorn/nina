---
title: "C2-09: Simulated night with failures"
tags:
  - work-item
  - c2
area: work-items
status: active
contentType: Reference
---

# C2-09: Simulated night with failures

Work item of workstream `C2` in [c2-work-items](c2-work-items.md), done in milestone `H8`, see [h8-release-gate](../../headless-core/04-milestones/h8-release-gate.md). Roadmap entry V59 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The variant of the simulated sequence in which a slew, a filter change and an image save fail, and the remaining failure tests per device operation. The night runs on the accelerated clock of [replaceable-clock](../../headless-core/03-target-design/replaceable-clock.md)

## Complete when

1. The result of the simulated night reports all 3 failures; this check is a release gate (decision CD27)
2. The count of device operations without a failure test is reported, with the list
3. The night covers at least 8 hours of simulated time from dusk to dawn and ends in CI in under 20 minutes

## Does not count as complete

- A report of the count without the list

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
