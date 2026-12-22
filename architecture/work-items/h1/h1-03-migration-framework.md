---
title: "H1-03: Migration framework"
tags:
  - work-item
  - h1
area: work-items
status: active
contentType: Reference
---

# H1-03: Migration framework

Work item of milestone `H1` in [h1-work-items](h1-work-items.md), from the deliverables of [h1-user-data-migration-and-settings-store](../../headless-core/04-milestones/h1-user-data-migration-and-settings-store.md). Roadmap entry V02 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Copy, staged migration on the stored form, validation by loading, the record of what was migrated and import on request

## Complete when

1. Every corpus file passes the migration tests
2. After a version 4 first start every file under the 3.x locations has the hash it had before
3. A test with a damaged 3.x profile ends with a clear report and a usable version 4 start
4. The record of a migration run names every migrated file and step

## Does not count as complete

- A migration that writes below a 3.x folder
- A corpus file removed because it fails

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
