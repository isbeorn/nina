---
title: "C5-02: Compatibility paths become migration steps"
tags:
  - work-item
  - c5
area: work-items
status: active
contentType: Reference
---

# C5-02: Compatibility paths become migration steps

Work item of workstream `C5` in [c5-work-items](c5-work-items.md), done in milestone `H1`, see [h1-user-data-migration-and-settings-store](../../headless-core/04-milestones/h1-user-data-migration-and-settings-store.md). Roadmap entry V02 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The paths in runtime code that convert old profile and layout forms at load time, listed in [legacy-and-outdated-code-findings](../../code-health/01-findings/legacy-and-outdated-code-findings.md)

## Complete when

1. Each listed path is removed from runtime code and has a migration step with a corpus test
2. The corpus still migrates

## Does not count as complete

- A path removed without a step, where the corpus holds a file that needs it

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
