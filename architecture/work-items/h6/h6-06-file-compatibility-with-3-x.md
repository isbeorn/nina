---
title: "H6-06: File compatibility with 3.x"
tags:
  - work-item
  - h6
area: work-items
status: active
contentType: Reference
---

# H6-06: File compatibility with 3.x

Work item of milestone `H6` in [h6-work-items](h6-work-items.md), from the deliverables of [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md). Roadmap entry V48 in [v4-stage-4-top-and-release](../../roadmap/v4-stage-4-top-and-release.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- No change to stored names, the preservation of unknown entities from [h0-12-unknown-entities-keep-their-content](../h0/h0-12-unknown-entities-keep-their-content.md) on the headless assembly, and the round-trip test in CI (revised decision HD11)

## Complete when

1. Every sequence, template and target of the corpus loads; entities of missing plugins or newer versions load as unknown entities and preserve their original `$type` and properties when saved in either version
2. A sequence saved by version 4 loads again with equal content, and loads in a 3.x build with the same entity tree, in CI
3. A comparison of the stored type names with 3.x shows no change

## Does not count as complete

- A round trip checked once by hand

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
