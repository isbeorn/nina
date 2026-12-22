---
title: "C4-02: Nullable in the foundation libraries"
tags:
  - work-item
  - c4
area: work-items
status: active
contentType: Reference
---

# C4-02: Nullable in the foundation libraries

Work item of workstream `C4` in [c4-work-items](c4-work-items.md), done in milestone `H2`, see [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md). Roadmap entry V17 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Project-wide `<Nullable>enable</Nullable>` with warnings as errors across `NINA.Core`, `NINA.Profile`, `NINA.Astrometry`, `NINA.Core.WPF` and `NINA.Core.Windows` (revised decision CD3)

## Complete when

1. All 5 projects build with project-wide nullable warnings as errors and 0 `#nullable disable` directives outside generated code
2. The count of `!` operators is reported, and each has a reason
3. The corpus still loads

## Does not count as complete

- `#nullable disable` at the top of a non-generated file
- A `!` where a null can arrive at run time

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
