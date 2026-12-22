---
title: "C1-05: Build conventions for nullable and async code"
tags:
  - work-item
  - c1
area: work-items
status: active
contentType: Reference
---

# C1-05: Build conventions for nullable and async code

Work item of workstream `C1` in [c1-work-items](c1-work-items.md), executed in stage 1 as the version 4 line opens. Roadmap entry V07 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The agreed forms for bindings, imports and serialized types under project-wide nullable (CD3); the pinned threading analyzer rule set (`VSTHRD002`, `VSTHRD100`, `VSTHRD110`, `VSTHRD103`, `CS4014`, `CA2016`, excluding `VSTHRD200` per CD15) at warning level in every project; the `ConfigureAwait(false)` policy for headless libraries; the warnings for the catch rule

## Complete when

1. The forms are written down in the repository, each with an example
2. Every project of the solution has the analyzers at warning level
3. The reports of roadmap entry P05 run with these analyzers

## Does not count as complete

- A project excluded from the analyzers through its project file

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
