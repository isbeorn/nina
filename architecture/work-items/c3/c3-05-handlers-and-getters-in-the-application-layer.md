---
title: "C3-05: Handlers and getters in the application layer"
tags:
  - work-item
  - c3
area: work-items
status: active
contentType: Reference
---

# C3-05: Handlers and getters in the application layer

Work item of workstream `C3` in [c3-work-items](c3-work-items.md), done in milestone `H5`, see [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md). Roadmap entry V46 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `async void` handlers that can lose an exception, and property getters that block or start work, in `NINA.Application`

## Complete when

1. The threading analyzers are errors in `NINA.Application`
2. The report shows 0 blocking waits in the project, and each `async void` method is an event handler that catches its failures

## Does not count as complete

- A suppression without a reason
- `async void` replaced by a discarded task

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
