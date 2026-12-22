---
title: "H5-09: NINA.Application opens as an empty layer"
tags:
  - work-item
  - h5
area: work-items
status: active
contentType: Reference
---

# H5-09: NINA.Application opens as an empty layer

Work item of milestone `H5` in [h5-work-items](h5-work-items.md), done early in stage 1, from the deliverables of [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md). Roadmap entry V63 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The project between `NINA.PlateSolving` and `NINA.WPF.Base`, with nullable on, the analyzers and a registration method (decisions HD14 and HD17)

## Complete when

1. The application starts with a service that is registered from `NINA.Application`
2. A WPF type or a reference to a Windows-layer assembly in the project fails the build
3. `NINA.WPF.Base` references `NINA.Application`, and no reference leads back

## Does not count as complete

- A project that nothing registers from
- A WPF reference allowed until H5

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
