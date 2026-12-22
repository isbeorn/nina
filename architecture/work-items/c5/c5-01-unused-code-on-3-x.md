---
title: "C5-01: Unused code on 3.x"
tags:
  - work-item
  - c5
area: work-items
status: active
contentType: Reference
---

# C5-01: Unused code on 3.x

Work item of workstream `C5` in [c5-work-items](c5-work-items.md), done on the 3.x line before version 4 opens. Roadmap entry P01 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `StarDataImport`, `NINA.Sequencer/Logic/ValConverter.cs`, the backup project file of the Accord fork and the x86 branch of the native loader are deleted (decision CD13 for the first 3)

## Complete when

1. The solution builds and the test suite passes without them
2. A search of projects and scripts finds no reference to them

## Does not count as complete

- A file excluded from the build and left in the repository

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
