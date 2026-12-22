---
title: "C3-02: Task helper and the handler for unobserved failures"
tags:
  - work-item
  - c3
area: work-items
status: active
contentType: Reference
---

# C3-02: Task helper and the handler for unobserved failures

Work item of workstream `C3` in [c3-work-items](c3-work-items.md), delivered in stage 1 (`V07`) and applied across the 3 foundation projects in milestone `H2`, see [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md). Roadmap entry V07 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The global unobserved task exception handler (carried forward from P03) and the helper that observes a discarded task, applied across the 3 foundation projects

## Complete when

1. The helper has tests for a faulted and for a canceled task
2. The report shows 0 discarded tasks outside the helper in the 3 foundation projects

## Does not count as complete

- A discard hidden by assigning the task to an unused variable

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
