---
title: "H2-11: Replaceable clock in the foundation libraries"
tags:
  - work-item
  - h2
area: work-items
status: active
contentType: Reference
---

# H2-11: Replaceable clock in the foundation libraries

Work item of milestone `H2` in [h2-work-items](h2-work-items.md), from the deliverables of [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md). Roadmap entry V66 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `NINA.Core`, `NINA.Profile` and `NINA.Astrometry` take time, waits and timers from `TimeProvider`, and an analyzer rule refuses direct use, as designed in [replaceable-clock](../../headless-core/03-target-design/replaceable-clock.md)

## Complete when

1. The analyzer rule is an error in the 3 projects, and a direct read added on purpose fails the build
2. A search finds no direct read or wait in the 3 projects outside the exceptions, each with its reason
3. A test of the shared wait helper with a fixed clock ends without waiting in real time, and a cancelled wait ends at once

## Does not count as complete

- A static clock that a test replaces for the whole process
- A wrapper with its own interface around `TimeProvider`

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
