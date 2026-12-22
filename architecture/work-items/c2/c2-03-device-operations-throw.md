---
title: "C2-03: Device operations throw"
tags:
  - work-item
  - c2
area: work-items
status: active
contentType: Reference
---

# C2-03: Device operations throw

Work item of workstream `C2` in [c2-work-items](c2-work-items.md), done in milestone `H4`, see [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md). Roadmap entry V32c in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- A failed device operation throws the typed exception; the ASCOM wrapper reports driver errors; the state is read back for roof or shutter, cover and park (decision CD19)

## Complete when

1. A scan of the device interfaces finds no member that reports failure through its return value
2. Each simulator operation fails with the typed exception when a failure is injected
3. A test shows that an ASCOM driver error reaches the caller as the typed exception with the driver's message
4. A test per safety-relevant state shows a failure when the state read back differs from the request

## Does not count as complete

- A wrapper that turns the exception back into `false`
- A state read back and logged, without a failure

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
