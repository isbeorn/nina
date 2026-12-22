---
title: "M8-03: Migration of detector settings in profiles"
tags:
  - work-item
  - m8
area: work-items
status: active
contentType: Reference
---

# M8-03: Migration of detector settings in profiles

Work item of milestone `M8` in [m8-work-items](m8-work-items.md), from the deliverables of [m8-version-4-release-gates](../../image-pipeline/05-milestones/m8-version-4-release-gates.md). Roadmap entry V58 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The migration step for selection, settings, the notice, plugin detectors and the selection key, on the copy only

## Complete when

1. Migration tests pass on 3.x profile fixtures with NINA v1 selected, with a plugin detector selected and with no selection
2. The 3.x fixture files have the same hashes before and after a migration run
3. A test shows the notice once per affected profile and not again
4. Each detection setting is mapped to its v2 parameter or dropped with a recorded reason

## Does not count as complete

- A step that writes to a 3.x file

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
