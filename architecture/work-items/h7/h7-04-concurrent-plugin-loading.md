---
title: "H7-04: Concurrent plugin loading"
tags:
  - work-item
  - h7
area: work-items
status: active
contentType: Reference
---

# H7-04: Concurrent plugin loading

Work item of milestone `H7` in [h7-work-items](h7-work-items.md), from the deliverables of [h7-plugin-system](../../headless-core/04-milestones/h7-plugin-system.md). Roadmap entry V54 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Plugins load concurrently, with a defined order for what stays sequential

## Complete when

1. A test loads several plugins concurrently, and repeated runs show no failure
2. The load time with the test plugin set is below the sequential baseline
3. Repeated starts produce the same set of loaded plugins

## Does not count as complete

- A lock around the whole load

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
