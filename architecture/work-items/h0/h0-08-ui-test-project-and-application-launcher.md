---
title: "H0-08: UI test project and application launcher"
tags:
  - work-item
  - h0
area: work-items
status: active
contentType: Reference
---

# H0-08: UI test project and application launcher

Work item of milestone `H0` in [h0-work-items](h0-work-items.md), from the deliverables of [h0-guardrails-fixtures-and-spikes](../../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md). Roadmap entry P23 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- A test project of its own with FlaUI that starts the built application, waits for the main window and closes the application
- On a failure it stores a screenshot, the log of the application and the tree of UI elements with the test result

## Complete when

1. A test starts the application and closes it with exit code 0
2. A flow broken on purpose fails with its screenshot and log attached to the test result
3. A run of the unit tests in `NINA.Test` starts no UI test

## Does not count as complete

- A fixed wait in place of a wait for a condition
- An automatic retry of a failed flow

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
