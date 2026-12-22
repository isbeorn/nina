---
title: "H2-06: One native loader"
tags:
  - work-item
  - h2
area: work-items
status: active
contentType: Reference
---

# H2-06: One native loader

Work item of milestone `H2` in [h2-work-items](h2-work-items.md), from the deliverables of [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md). Roadmap entry V13 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- One loader on `NativeLibrary` resolving `External/<rid>/<folder>` via `RuntimeInformation.RuntimeIdentifier` (decision HD30) in place of the 3 copies; SOFA and NOVAS resolve on both systems

## Complete when

1. A search finds one loader and no hardcoded `x64` path assumption inside the loader
2. The astrometry reference tests produce the same values on Windows and on Linux, within the tolerances the tests state

## Does not count as complete

- A copy of the old loader kept for one library

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
