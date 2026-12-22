---
title: "H5-01: NINA.Application takes the logic layer"
tags:
  - work-item
  - h5
area: work-items
status: active
contentType: Reference
---

# H5-01: NINA.Application takes the logic layer

Work item of milestone `H5` in [h5-work-items](h5-work-items.md), from the deliverables of [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md). Roadmap entry V41b in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The logic files of `NINA.WPF.Base` and the service implementations of the executable project that a headless run needs

## Complete when

1. `NINA.Application` targets `net10.0`, and the dependency report shows 0 for it
2. `NINA.WPF.Base` and the executable contain no mediator and no view model that a headless package needs, checked against [application-layer-inventory](../../headless-core/01-current-state/application-layer-inventory.md)

## Does not count as complete

- A logic class left behind because it holds one WPF type

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
