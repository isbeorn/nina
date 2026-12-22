---
title: "H7-11: Supported contract surface"
tags:
  - work-item
  - h7
area: work-items
status: active
contentType: Reference
---

# H7-11: Supported contract surface

Work item of milestone `H7` in [h7-work-items](h7-work-items.md), from the deliverables of [h7-plugin-system](../../headless-core/04-milestones/h7-plugin-system.md). Roadmap entry V64 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The groups and sides of every public type, the analyzer warning and the stored binary test plugin, as designed in [plugin-contract-surface](../../headless-core/03-target-design/plugin-contract-surface.md) (decision HD32)

## Complete when

1. The API baseline lists the group of every public type and the side of every interface
2. Every type that a published plugin references is supported or named in the guide with its replacement
3. A plugin that uses an unsupported type gets the warning in a test build
4. The stored plugin loads and runs without a rebuild on a later build of the line
5. A test shows that a plugin built against a version below the raised plugin minimum version is listed with a message and is not loaded

## Does not count as complete

- A list written by hand that the build does not check
- A stored test plugin that CI builds again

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
5. none
