---
title: "H7-02: View contributions in the Windows layer"
tags:
  - work-item
  - h7
area: work-items
status: active
contentType: Reference
---

# H7-02: View contributions in the Windows layer

Work item of milestone `H7` in [h7-work-items](h7-work-items.md), from the deliverables of [h7-plugin-system](../../headless-core/04-milestones/h7-plugin-system.md). Roadmap entry V53b in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The Windows layer merges the dictionaries of loaded plugins (decision HD25), looks templates up through one resolver and logs a plugin key that equals a NINA key (decision HD24)

## Complete when

1. Plugin templates, panels and options pages appear as before in the WPF application
2. A test with a plugin dictionary that defines a published key finds the plugin name and the key in the log
3. The selectors that look for a plugin template read no application resource directly

## Does not count as complete

- A selector left on the direct lookup because it works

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
