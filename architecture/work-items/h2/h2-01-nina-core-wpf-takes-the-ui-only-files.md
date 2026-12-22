---
title: "H2-01: NINA.Core.WPF takes the UI-only files"
tags:
  - work-item
  - h2
area: work-items
status: active
contentType: Reference
---

# H2-01: NINA.Core.WPF takes the UI-only files

Work item of milestone `H2` in [h2-work-items](h2-work-items.md), from the deliverables of [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md). Roadmap entry V14b in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The UI-only files of `NINA.Core` and the 6 converters of `NINA.Astrometry` move to the Windows layer
- The types that plugin XAML names get their final assembly (decision HD23)

## Complete when

1. `NINA.Core` targets `net10.0`, and the dependency report shows 0 for it
2. The moved files are counted against [foundation-libraries-inventory](../../headless-core/01-current-state/foundation-libraries-inventory.md), and each file that stayed has a recorded reason
3. The XAML baseline records the assembly of each moved type that plugin XAML names
4. The WPF application passes the Windows suite

## Does not count as complete

- `UseWPF` kept under a condition
- A second target framework for a Windows build of the same project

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
4. none
