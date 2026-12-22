---
title: "H5-02: View models without WPF"
tags:
  - work-item
  - h5
area: work-items
status: active
contentType: Reference
---

# H5-02: View models without WPF

Work item of milestone `H5` in [h5-work-items](h5-work-items.md), from the deliverables of [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md). Roadmap entry V42 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Images as buffers, plot data as series and the dispatcher through the seam

## Complete when

1. A metadata scan of `NINA.Application` finds no WPF type in a public signature
2. Equipment panels, imaging, autofocus and framing work in the WPF application, shown by the UI smoke suite of [ui-smoke-tests](../../headless-core/03-target-design/ui-smoke-tests.md), and by a recorded manual check for what the suite has no flow for

## Does not count as complete

- A view model that hands out an object typed as `object` which is a WPF type at run time

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
