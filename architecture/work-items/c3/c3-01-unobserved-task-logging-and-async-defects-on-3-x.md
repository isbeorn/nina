---
title: "C3-01: Unobserved task logging and async defects on 3.x"
tags:
  - work-item
  - c3
area: work-items
status: active
contentType: Reference
---

# C3-01: Unobserved task logging and async defects on 3.x

Work item of workstream `C3` in [c3-work-items](c3-work-items.md), done on the 3.x line before version 4 opens. Roadmap entry P03 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- A handler that logs unobserved task exceptions; the start and stop defects of `DeviceUpdateTimer`; the missing `await` in the Oasis filter wheel; the unbounded wait in `TargetController.Weight`; the watchdog cancel race

## Complete when

1. Tests show that start, stop and restart of the poller leave at most one loop
2. An exception in a discarded task appears in the log
3. Each of the other 3 defects has a test that failed before the fix
4. The public API baseline is unchanged

## Does not count as complete

- A fix without a test that shows the defect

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
