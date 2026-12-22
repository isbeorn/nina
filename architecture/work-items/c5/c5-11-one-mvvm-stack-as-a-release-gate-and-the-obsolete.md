---
title: "C5-11: One MVVM stack as a release gate, and the obsolete report"
tags:
  - work-item
  - c5
area: work-items
status: active
contentType: Reference
---

# C5-11: One MVVM stack as a release gate, and the obsolete report

Work item of workstream `C5` in [c5-work-items](c5-work-items.md), done in milestone `H8`, see [h8-release-gate](../../headless-core/04-milestones/h8-release-gate.md). Roadmap entry V60 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The gate of revised decision CD27 for the MVVM stack, and the report on obsolete members

## Complete when

1. A scan of the release commit finds no MVVM Light copy (`GalaSoft`) and no NINA-owned `RelayCommand` or `AsyncCommand` (`BaseINPC` stays as a thin `ObservableObject` wrapper, revised CD10)
2. The release report lists every remaining `[Obsolete]` member with its reason

## Does not count as complete

- A scan that leaves out the test projects without saying so

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
