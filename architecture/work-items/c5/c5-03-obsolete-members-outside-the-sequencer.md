---
title: "C5-03: Obsolete members outside the sequencer"
tags:
  - work-item
  - c5
area: work-items
status: active
contentType: Reference
---

# C5-03: Obsolete members outside the sequencer

Work item of workstream `C5` in [c5-work-items](c5-work-items.md), executed in stage 1 before files move between assemblies. Roadmap entry V06 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The members marked obsolete outside `NINA.Sequencer` (except `SerializableINPC`, which stays for the 7 data-contract types and drops its `[Obsolete]` attribute in V05 per decision CD10); values that old profiles need become migration steps (decision CD11)

## Complete when

1. A search finds no `[Obsolete]` attribute outside `NINA.Sequencer` and the vendor SDK files; the count before is measured again and recorded
2. Each removed member is in the API difference
3. The corpus still migrates

## Does not count as complete

- An attribute removed while a deprecated member stays (other than `SerializableINPC`, explicitly retained by CD10)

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
