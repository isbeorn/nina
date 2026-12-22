---
title: "C2-10: Report on the catch rule"
tags:
  - work-item
  - c2
area: work-items
status: active
contentType: Reference
---

# C2-10: Report on the catch rule

Work item of workstream `C2` in [c2-work-items](c2-work-items.md), done in milestone `H8`, see [h8-release-gate](../../headless-core/04-milestones/h8-release-gate.md). Roadmap entry V60 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The count of empty `catch` blocks without a comment and of `catch` blocks for every exception outside the 4 boundaries (decision CD18)

## Complete when

1. Both counts are in the release report, per project
2. Each remaining block of the second kind has a reviewed reason in a comment

## Does not count as complete

- A comment added to an empty `catch` that says nothing about why the failure is safe to drop

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
