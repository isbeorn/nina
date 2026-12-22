---
title: "H2-07: NINA.Profile and NINA.Astrometry without WPF"
tags:
  - work-item
  - h2
area: work-items
status: active
contentType: Reference
---

# H2-07: NINA.Profile and NINA.Astrometry without WPF

Work item of milestone `H2` in [h2-work-items](h2-work-items.md), from the deliverables of [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md). Roadmap entry V15 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- No dispatcher or window in `NINA.Profile`, instance signalling in the executable and the color migration step (`SerializableINPC` stays for the 7 data-contract types per revised decision CD10)

## Complete when

1. Both projects target `net10.0`, and the dependency report shows 0 for each
2. The corpus migrates with the color step, and the migrated colors equal the source colors
3. A profile saved by version 4 loads again with equal values

## Does not count as complete

- A stored member renamed without a migration step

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
