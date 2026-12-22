---
title: "C5-05: Accord math and statistics packages"
tags:
  - work-item
  - c5
area: work-items
status: active
contentType: Reference
---

# C5-05: Accord math and statistics packages

Work item of workstream `C5` in [c5-work-items](c5-work-items.md), done in milestone `H2`, see [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md). Roadmap entry V18 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Each use of `Accord`, `Accord.Math` and `Accord.Statistics` outside the fork gets a replacement, with reference values for the numerical ones (decision CD14)

## Complete when

1. No host project references the 3 packages (`Accord`, `Accord.Math`, `Accord.Statistics`); only the `Accord.Imaging` fork retains them until V25 (`M7`) deletes the fork and verifies 0 references across the solution
2. The reference tests for interpolation and fitting pass with documented tolerances, against values produced with the Accord code
3. The license files no longer list the 3 packages

## Does not count as complete

- Accord source copied into the solution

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
