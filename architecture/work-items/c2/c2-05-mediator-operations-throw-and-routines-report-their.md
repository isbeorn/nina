---
title: "C2-05: Mediator operations throw, and routines report their failures"
tags:
  - work-item
  - c2
area: work-items
status: active
contentType: Reference
---

# C2-05: Mediator operations throw, and routines report their failures

Work item of workstream `C2` in [c2-work-items](c2-work-items.md), done in milestone `H5`, see [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md). Roadmap entry V43 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The mediator contracts lose their failure values; meridian flip and dither follow decisions CD6 and CD7, autofocus and centering report their failures; guiding restarts on every exit path; notifications move to the boundaries (decision CD17)

## Complete when

1. A scan finds no mediator method that returns a failure value
2. A test per operation shows that an injected failure fails the calling instruction
3. Tests show the decided behavior of flip and dither, a reported failure of autofocus and centering, and the restart of guiding after a failure
4. The count of notification calls below a boundary is 0, or each remaining call has a recorded reason

## Does not count as complete

- A mediator method that throws and a caller that catches and continues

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
