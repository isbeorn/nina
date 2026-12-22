---
title: "H2-10: Database layer on Microsoft.Data.Sqlite"
tags:
  - work-item
  - h2
area: work-items
status: active
contentType: Reference
---

# H2-10: Database layer on Microsoft.Data.Sqlite

Work item of milestone `H2` in [h2-work-items](h2-work-items.md), from the deliverables of [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md). Roadmap entry V14a in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- `NINADbContext` migrates from Entity Framework 6 and `System.Data.SQLite` to `Microsoft.Data.Sqlite` (decision HD29); all 15 SQL migration scripts and `NINA.Astrometry/DatabaseInteraction.cs` queries run directly on `Microsoft.Data.Sqlite`, public `DatabaseInteraction.GetContext()` is removed and migration SQL errors are no longer swallowed

## Complete when

1. Neither `EntityFramework` nor `System.Data.SQLite` is referenced anywhere in the solution
2. All 9 tables, 15 SQL migration scripts and `DatabaseInteraction` catalog queries pass on Windows, and on Linux as soon as the Linux job of V15 runs
3. Migration SQL failures propagate as exceptions instead of being caught and ignored

## Does not count as complete

- Keeping Entity Framework 6 behind a conditional Windows branch
- Swallowing SQL migration errors during database initialization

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
