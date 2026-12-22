---
title: "C3-08: Async gate of the release"
tags:
  - work-item
  - c3
area: work-items
status: active
contentType: Reference
---

# C3-08: Async gate of the release

Work item of workstream `C3` in [c3-work-items](c3-work-items.md), done in milestone `H8`, see [h8-release-gate](../../headless-core/04-milestones/h8-release-gate.md). Roadmap entry V60 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The threading analyzers are errors in every project inside the headless boundary (decision CD27)

## Complete when

1. Every project inside the boundary builds with the threading diagnostics as errors
2. The release report lists each suppression with its reason, and the counts of blocking waits, `async void` methods and discarded tasks per project

## Does not count as complete

- A rule lowered to a warning in one project

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
