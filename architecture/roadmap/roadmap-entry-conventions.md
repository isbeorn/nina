---
title: How roadmap entries are written and tracked
tags:
  - roadmap
  - meta
  - conventions
area: roadmap
status: active
contentType: Reference
---

# How roadmap entries are written and tracked

A roadmap entry is one logical piece of work that fits one pull request. The roadmap turns the milestones of the 3 plans into such entries, split into prework on 3.x and work on the version 4 line. Status is tracked in one place, the board in [00-Roadmap-Index](00-Roadmap-Index.md). This page defines the identifiers, the fields of an entry, the status values and the rules for changing the roadmap. The writing rules are those of [architecture-style-guide](../architecture-style-guide.md).

## Identifiers

Three kinds of identifier exist, and none is reused or renumbered:

- **`P01` and up**: prework that can be done on 3.x, in [v3-prework](v3-prework.md)
- **`V01` and up**: work on the version 4 line, in the 4 stage notes
- **`A1` and up**: activities that are not a pull request, such as a hardware pass by testers, listed on the board

Identifiers of the plans keep their meaning: `M`, `H` and `C` are milestones and workstreams, `D`, `HD` and `CD` are decisions.

## Fields of an entry

Each entry has a heading and 5 fields:

- **Heading**: the identifier and a title that can serve as the title of the pull request
- **Scope**: what the pull request contains, as a list of results and not of steps
- **Sources**: the milestone notes and decisions the entry implements; the design is there, not in the entry
- **Depends on**: entries and activities that have to be merged or done first; "none" when it can start at once
- **Size**: an estimate in 3 classes, see below
- **Done when**: what a reviewer can check before the merge

An entry does not repeat the design. When scope and source disagree, the source note is right and the entry is corrected.

## Size classes

Sizes are estimates from the file counts in the inventories, not measurements:

| Class | Meaning |
| --- | --- |
| M | Up to about 50 files, or a tool, data set or test fixture |
| L | About 50 to 150 files, or a new contract with its callers |
| XL | More than about 150 files, in most cases a move or a mechanical change across a project |

An XL entry stays one pull request when its change is mechanical and reviewable by pattern. Otherwise it is split, see the rules below.

## Status values

The board uses 5 values:

| Status | Meaning |
| --- | --- |
| Open | Not started |
| Started | A branch exists |
| In review | A pull request is open; the board has its link |
| Merged | The pull request is merged, and the "done when" check held |
| Dropped | Not done; the board row says why in place of the link |

## Rules for changing the roadmap

Eight rules keep the roadmap usable over a long line:

- **One place for status**: only the board has a status; entry notes are not edited when work starts or ends
- **Split by letter**: an entry that turns out too large becomes `V14a` and `V14b`. Each part has its own row and its own entry text, and the identifier without a letter is not used any more
- **New work gets the next free number** in its series, and is placed in the stage it belongs to
- **A dropped entry stays listed** with its reason
- **Every merge builds**: an entry leaves the solution building and the Windows suite passing. An entry that changes a contract also changes its callers, so it is split by area and not into contract and callers
- **A check by a person is part of the entry**: one tester confirms a hardware change with the build of the pull request. An activity in the A series runs after the merge and gates a later entry
- **Dependencies are entries, not dates**: the roadmap has no calendar
- **A pull request names its entry** in the description, so the board row and the pull request point at each other

## What goes to 3.x after the line has opened

Prework merged before `develop` becomes version 4 is part of both lines. After that point, 2 kinds of change still go to the 3.x release branch under decision HD12 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md): fixes and small features. A failure fix goes to 3.x when it changes no interface (decision CD9 in [code-health-decision-log](../code-health/02-decisions/code-health-decision-log.md)). Each such change merges only together with its version 4 counterpart or a tracked item for it: a new entry on the board or a new work item, named in the pull request.

## Relation to the plans

The roadmap is derived from the plans and does not decide anything:

- **Milestones and gates**: [roadmap](../image-pipeline/05-milestones/roadmap.md), [headless-roadmap](../headless-core/04-milestones/headless-roadmap.md) and [code-health-roadmap](../code-health/04-milestones/code-health-roadmap.md)
- **Order between the plans**: [version-4-strategy](../version-4-strategy.md)
- **Open details**: [open-questions](../image-pipeline/06-open-items/open-questions.md), [headless-open-questions](../headless-core/05-open-items/headless-open-questions.md) and [code-health-open-questions](../code-health/05-open-items/code-health-open-questions.md); an entry that needs an answer first says so in its scope or sources

An entry is the unit of a pull request. The deliverables inside it are work items, each a note with completion checks and a record of its verification, defined in [work-item-conventions](../work-items/work-item-conventions.md). An entry with status Merged can still have a work item that is not verified, and a milestone closes on its work items.
