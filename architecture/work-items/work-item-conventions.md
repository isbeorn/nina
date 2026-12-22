---
title: How work items are written, tracked and verified
tags:
  - work-items
  - conventions
area: work-items
status: active
contentType: Reference
---

# How work items are written, tracked and verified

A work item is one deliverable of a milestone, in a note of its own. The note states what is in scope, which checks complete the item, which shortcuts do not count and what the verification found. This page defines the identifiers, the fields, the status values, the rules that apply to every item and the way an item is verified. [00-Work-Items-Index](00-Work-Items-Index.md) shows the progress.

## What a work item is and what it is not

A work item is smaller than a roadmap entry and answers another question.

- **Roadmap entry**: one pull request, tracked on the board in [00-Roadmap-Index](../roadmap/00-Roadmap-Index.md). Its status says whether the pull request is merged
- **Work item**: one deliverable of a milestone or workstream. Its status says whether the deliverable is complete, with evidence
- **Relation**: each item names the roadmap entry that delivers it, and [work-items-by-roadmap-entry](work-items-by-roadmap-entry.md) lists the items per entry. An entry delivers one or several items
- **Milestone**: a milestone closes on its work items, not on its roadmap entries. An entry can be merged while one of its items is not verified

## Identifiers and note names

An identifier is the prefix of its ledger and a number with 2 digits.

| Ledger | Prefix | Example |
| --- | --- | --- |
| Milestones of the image pipeline plan | `M0` to `M8` | `M4-03` |
| Milestones of the headless core plan | `H0` to `H8` | `H2-01` |
| Core driver plugin prework on 3.x | `HP` | `HP-05` |
| Workstreams of the code health plan | `C1` to `C6` | `C2-03` |

- **Note name**: the identifier in lower case and a short form of the title, such as `m4-03-pooled-frame-buffers-and-leases`
- **Folder**: one folder per ledger, with the ledger note, such as `m4-work-items`
- **Numbers stay**: a number is never used again, and a dropped item keeps its note
- **Workstream items**: an item of `C1` to `C6` also names the headless milestone in which it is done

## Fields of an item note

Every item note has the same 4 sections after its lead paragraph.

- **Lead paragraph**: the ledger, the plan note the item comes from and the roadmap entry that delivers it
- **Scope**: what the item covers, taken from the deliverable in the plan note
- **Complete when**: numbered checks. Each one can be observed: a test, a search, a scan, a measured value or a recorded manual check
- **Does not count as complete**: the shortcuts that would pass a check and miss the goal of this item
- **Record**: status, pull request, date of verification, result of the shortcut scan, a note and one line of evidence per check

The record uses the word `none` for a field that has no value yet.

## Status values

An item has one of 5 status values. Only the last 2 close an item.

| Status | Meaning | The record needs |
| --- | --- | --- |
| Open | Nothing is started | Nothing |
| Started | Work is in progress | Nothing |
| Done | The author states that the item is complete | The pull request |
| Verified | Every check was run again on the merged line and holds | The pull request, the date, the result of the shortcut scan and evidence for every check |
| Dropped | The owner decided that the item is not done | The reason in the note field |

Done is a claim. Verified is the result of the verification described below.

## Rules that apply to every item

Each item names its own shortcuts. These 10 rules apply to all items, and a change that breaks one of them does not complete an item.

1. **The replaced path is gone**: no second code path, no setting that selects the old behavior and no `[Obsolete]` member where the plan says remove
2. **No new suppression**: no `#pragma warning disable`, `SuppressMessage`, `NoWarn`, lowered analyzer severity or `#nullable disable` without a reason next to it
3. **No weakened test**: no test ignored, deleted or stripped of its assertions, and no expected value or threshold changed so that a check passes
4. **No placeholder**: no `NotImplementedException`, no empty method and no `TODO` in place of the work
5. **No dependency in disguise**: a Windows, WPF or Accord dependency that is reached through reflection, a string type name, `dynamic`, a platform branch or a second target framework is still there
6. **No swallowed failure**: no new empty `catch` and no `catch` for every exception outside the 4 boundaries of [failure-handling-rules](../code-health/03-target-rules/failure-handling-rules.md)
7. **Baselines move with a reason**: a change to an API baseline, the XAML baseline or reference data names what changed and why, in the pull request and in the record
8. **Counts are measured again**: a count in a plan note is a measurement of the past. The verification measures the current number and records it
9. **All of the scope**: an item that is partly done is not Done. The rest becomes a new item with its own number, and the first item's scope is cut to what was done
10. **The plan stays true**: when the work shows that a plan note is wrong, the note is corrected in the same pull request. A check is not reworded to fit the result

## How an item is verified

Verification is a separate step after the merge. It follows 5 steps.

1. Take the merged line at the commit that contains the pull request, not the branch of the pull request
2. Run the shortcut scan over the change and write its result into the record. Each finding gets a reason, or it is fixed first
3. Run every check under "Complete when" and write one line of evidence per check
4. Read the change against "Does not count as complete" and against the 10 rules
5. Set the status to Verified with the date, and run the progress tool

Three rules keep the result independent of the author's claim.

- **Evidence can be repeated**: a command with its result, a test name with the CI run, a file in the repository, or a measured value with its capture. "Reviewed", "works" and a pointer to the pull request description are not evidence
- **Another pair of eyes**: the verification does not reuse the author's statement. When an agent session wrote the change, the owner or another session verifies
- **A failed check reopens the item**: the status goes back to Started, and the note field says which check failed

## How items change

The list of items is not fixed. Four cases:

- **A new item**: gets the next number of its ledger and all 4 sections
- **A split**: the original keeps its number with a smaller scope, and the rest gets a new number
- **A dropped item**: needs a decision of the owner and its reason in the note field
- **A changed check**: needs the reason in the note field. A check that mirrors an exit gate changes only together with the gate in the plan note

## Tools

Two scripts in `work-items/tool` support the process.

```powershell
pwsh architecture/work-items/tool/Update-WorkItemProgress.ps1
pwsh architecture/work-items/tool/Find-Shortcuts.ps1 -Base develop
pwsh architecture/work-items/tool/Find-Shortcuts.ps1 -Base HEAD~1 -Head HEAD
```

- **`Update-WorkItemProgress.ps1`**: reads every item note and the board, reports broken rules and rebuilds the tables in the ledgers, in [00-Work-Items-Index](00-Work-Items-Index.md), in [work-items-by-roadmap-entry](work-items-by-roadmap-entry.md) and in the public page [version-4-roadmap](../version-4-roadmap.md). With `-Check` it writes nothing and fails when a table is out of date
- **`Find-Shortcuts.ps1`**: lists the lines that a change adds and that match a shortcut pattern, counts removed test lines and names changed baseline and reference files. Use `-Base develop` on a feature branch, or `-Base <parent-sha> -Head <merge-sha>` (such as `-Base HEAD~1 -Head HEAD`) when verifying on the merged `develop` line

The progress tool enforces 8 rules:

- Every item has the 4 sections, at least one check and at least one entry under "Does not count as complete"
- The roadmap entry of every item exists, and every roadmap entry has at least one item
- The status is one of the 5 values
- Done and Verified need a pull request
- Verified needs a date, the result of the shortcut scan and evidence for every check
- A date of verification is set only on a verified item
- Dropped needs its reason
- Every relative link in the vault points to an existing file, and no wikilink is used

The shortcut scan matches text patterns. It finds candidates and misses what it has no pattern for, so it supports steps 2 and 4 and does not replace them.
