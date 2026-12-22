---
title: "M5-03: Inspection features on frame regions"
tags:
  - work-item
  - m5
area: work-items
status: active
contentType: Reference
---

# M5-03: Inspection features on frame regions

Work item of milestone `M5` in [m5-work-items](m5-work-items.md), from the deliverables of [m5-display-proxy-and-ui-thread](../../image-pipeline/05-milestones/m5-display-proxy-and-ui-thread.md). Roadmap entry V29 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Pixel peeper, aberration inspector and Bahtinov analyzer read frame regions
- The flat wizard shows its image through the viewport and no longer binds `ImageControl.Image` (`NINA/View/FlatWizard/FlatWizardView.xaml:411`)

## Complete when

1. None of the 3 features and not the flat wizard reads the panel's bitmap
2. Zoom, pan, pixel peeper, aberration inspector, Bahtinov analyzer, crosshair, star overlays and sub-sample selection work on a mono and on a color frame, shown by the UI smoke suite of [ui-smoke-tests](../../headless-core/03-target-design/ui-smoke-tests.md), and by a recorded manual check for what the suite has no flow for

## Does not count as complete

- A manual check on a mono frame only

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
