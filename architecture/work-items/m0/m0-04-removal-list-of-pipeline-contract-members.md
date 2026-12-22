---
title: "M0-04: Removal list of pipeline contract members"
tags:
  - work-item
  - m0
area: work-items
status: active
contentType: Reference
---

# M0-04: Removal list of pipeline contract members

Work item of milestone `M0` in [m0-work-items](m0-work-items.md), from the deliverables of [m0-safety-net-and-baselines](../../image-pipeline/05-milestones/m0-safety-net-and-baselines.md). Roadmap entry P06 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The checked-in list with one row per public member that the rule in [m0-safety-net-and-baselines](../../image-pipeline/05-milestones/m0-safety-net-and-baselines.md) covers, with its replacement, the milestone that removes it and the plugins that reference it
- The metadata scan that produces the rows

## Complete when

1. A rerun of the scan reproduces the member column of the list, except for rows added by hand, which are marked and name their reason
2. Every row names a replacement or states that there is none, and names the removing milestone
3. `IImageControlVM.Image` is on the list (decision D17)

## Does not count as complete

- A list written by hand without the scan
- A row without a replacement entry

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
