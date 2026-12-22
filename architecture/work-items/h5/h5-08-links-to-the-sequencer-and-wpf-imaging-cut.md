---
title: "H5-08: Links to the sequencer and to WPF imaging are cut"
tags:
  - work-item
  - h5
area: work-items
status: active
contentType: Reference
---

# H5-08: Links to the sequencer and to WPF imaging are cut

Work item of milestone `H5` in [h5-work-items](h5-work-items.md), from the deliverables of [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md). Roadmap entry V41a in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The dependencies of `FlatWizardVM`, `SkyAtlasVM` and `FramingAssistantVM` on `NINA.Sequencer` are inverted or move to `NINA.Composition` (decision HD17)
- `SkySurvey` encodes, resizes and composes with `Magick.NET-Q16` (decision HD31)

## Complete when

1. The logic files listed in [application-layer-inventory](../../headless-core/01-current-state/application-layer-inventory.md) name no type of `NINA.Sequencer`
2. The sky survey files name no type of `System.Windows.Media`
3. A framing image of 3 recorded coordinates matches the 3.x image within the tolerance written into the test

## Does not count as complete

- A link kept through `object` or reflection
- An image comparison by eye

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
