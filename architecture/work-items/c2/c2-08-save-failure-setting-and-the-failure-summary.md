---
title: "C2-08: Save failure setting and the failure summary"
tags:
  - work-item
  - c2
area: work-items
status: active
contentType: Reference
---

# C2-08: Save failure setting and the failure summary

Work item of workstream `C2` in [c2-work-items](c2-work-items.md), done in milestone `H6`, see [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md). Roadmap entry V50 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The setting of a sequence for a failed image save with stop, pause and continue (decision CD5), the pause and resume it needs, and the summary of failures

## Complete when

1. With an injected save failure the sequence stops, pauses or continues as set, one test per value
2. A sequence without the setting defaults to `stop` per decision CD5, rather than silently continuing after losing frames as 3.x does
3. The summary lists the failure in the sequencer view and at the end of a run

## Does not count as complete

- A setting that is stored and not read by the engine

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
