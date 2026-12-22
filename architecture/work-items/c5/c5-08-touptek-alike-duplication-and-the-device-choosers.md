---
title: "C5-08: ToupTek-alike duplication and the device choosers"
tags:
  - work-item
  - c5
area: work-items
status: active
contentType: Reference
---

# C5-08: ToupTek-alike duplication and the device choosers

Work item of workstream `C5` in [c5-work-items](c5-work-items.md), split across milestone `H4` (ToupTek-alike SDK wrappers in V35) and milestone `H5` (device choosers in `NINA.WPF.Base` in V42, after P14 removes vendor creation on 3.x), see [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md) and [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md). Roadmap entry V35 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers the ToupTek-alike part and V42 delivers the chooser part. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Evaluate code generation or dynamic native bindings to reduce duplication across the 7 thin ToupTek-alike `*SDKWrapper.cs` adapters (`ToupTekAlikeCamera.cs` already shares camera logic), and share one enumeration helper across the device choosers in `NINA.WPF.Base`

## Complete when

1. The ToupTek-alike duplication approach is implemented and measured before and after, and the device choosers share one enumeration in V42
2. The hardware pass for at least 2 brands is recorded after the change

## Does not count as complete

- A shared base that the wrappers copy instead of use

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
