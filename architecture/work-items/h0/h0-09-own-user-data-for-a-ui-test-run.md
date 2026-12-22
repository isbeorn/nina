---
title: "H0-09: Own user data for a UI test run"
tags:
  - work-item
  - h0
area: work-items
status: active
contentType: Reference
---

# H0-09: Own user data for a UI test run

Work item of milestone `H0` in [h0-work-items](h0-work-items.md), from the deliverables of [h0-guardrails-fixtures-and-spikes](../../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md). Roadmap entry P23 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The start option that puts the user data of a run into its own folder, and the prepared profile of the suite

## Complete when

1. After a local run the profile files of the user have the hashes they had before
2. Two runs in a row start from the same state
3. [ui-smoke-tests](../../headless-core/03-target-design/ui-smoke-tests.md) records what the option does not redirect on 3.x

## Does not count as complete

- A suite that runs against the profile folder of the user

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
