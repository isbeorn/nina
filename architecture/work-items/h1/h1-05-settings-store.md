---
title: "H1-05: Settings store"
tags:
  - work-item
  - h1
area: work-items
status: active
contentType: Reference
---

# H1-05: Settings store

Work item of milestone `H1` in [h1-work-items](h1-work-items.md), from the deliverables of [h1-user-data-migration-and-settings-store](../../headless-core/04-milestones/h1-user-data-migration-and-settings-store.md). Roadmap entry V03 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The store with one file per owner, atomic writes and a lock per section; the host values moved; `System.Configuration` removed from the host

## Complete when

1. The dependency report shows 0 uses of `Properties.Settings` in the host
2. A test interrupts a write, and the store loads the previous file
3. The host projects have no reference to `System.Configuration`

## Does not count as complete

- A wrapper that still reads `user.config` at run time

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
