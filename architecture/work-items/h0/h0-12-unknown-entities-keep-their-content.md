---
title: "H0-12: Unknown sequence entities keep their content on 3.x"
tags:
  - work-item
  - h0
area: work-items
status: active
contentType: Reference
---

# H0-12: Unknown sequence entities keep their content on 3.x

Work item of milestone `H0` in [h0-work-items](h0-work-items.md), from the deliverables of [h0-guardrails-fixtures-and-spikes](../../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md). Roadmap entry P24 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The 4 placeholder types keep the stored JSON of an unknown or failed entity and write it with new reference numbers (decisions HD11 and HD12), as designed in [unknown-entity-preservation](../../headless-core/03-target-design/unknown-entity-preservation.md)
- A value of a known entity that was first stored inside an unknown entity is restored on load

## Complete when

1. The 6 test cases of [unknown-entity-preservation](../../headless-core/03-target-design/unknown-entity-preservation.md) pass on the real converters, for the file reader and for the converter path
2. Every corpus file with plugin entities keeps all stored values after 3 loads and saves without the plugins, compared by content and not by reference number
3. A trigger and a condition that throw while they load stay a trigger and a condition, and keep their content
4. A search for duplicate `$id` values in every file that the tests save returns nothing

## Does not count as complete

- The original text written back with its old reference numbers
- A backup copy of the file in place of preservation
- A test with one unknown instruction and no shared object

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
