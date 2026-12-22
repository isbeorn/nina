---
title: "H1-01: Path service"
tags:
  - work-item
  - h1
area: work-items
status: active
contentType: Reference
---

# H1-01: Path service

Work item of milestone `H1` in [h1-work-items](h1-work-items.md), from the deliverables of [h1-user-data-migration-and-settings-store](../../headless-core/04-milestones/h1-user-data-migration-and-settings-store.md). Roadmap entry V01 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- One headless service returns the version 4 folders and the database file, and the static path fields are removed
- Paths built in code use the service, among them the database path in `NINA.Astrometry/DatabaseInteraction.cs:42`

## Complete when

1. A search for the former static path fields returns nothing
2. A 3.x build and a version 4 build start alternately on one machine, each with its own data and plugins
3. A search for `localappdata` and `LocalApplicationData` finds the path service and the migration only
4. A version 4 session with a catalog search and a sequence leaves every file of the 3.x data folder byte-identical, `NINA.sqlite` included

## Does not count as complete

- A static field that forwards to the service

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
