---
title: "C2-02: Exception type and the command boundary"
tags:
  - work-item
  - c2
area: work-items
status: active
contentType: Reference
---

# C2-02: Exception type and the command boundary

Work item of workstream `C2` in [c2-work-items](c2-work-items.md), done in milestone `H2`, see [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md). Roadmap entry V16 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The exception type for device operations (decision CD16), and the command boundary that reports a failure through the notification seam and logs it (decision CD17)

## Complete when

1. The type is public in the headless core
2. A test shows that the command boundary reports an exception through the notification seam and logs it

## Does not count as complete

- A command that catches the exception before the boundary sees it

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
