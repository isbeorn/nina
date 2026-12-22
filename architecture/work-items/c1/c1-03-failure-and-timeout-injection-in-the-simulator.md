---
title: "C1-03: Failure and timeout injection in the simulator devices"
tags:
  - work-item
  - c1
area: work-items
status: active
contentType: Reference
---

# C1-03: Failure and timeout injection in the simulator devices

Work item of workstream `C1` in [c1-work-items](c1-work-items.md), done on the 3.x line before version 4 opens. Roadmap entry P04 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Each simulated device can be told from a test to fail or to time out on its next operation

## Complete when

1. A test makes a simulated slew, a filter change and an exposure fail on request
2. Every simulated device kind offers both a failure and a timeout
3. Without a request from a test the simulators behave as before

## Does not count as complete

- Injection for the 3 operations of the test only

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
