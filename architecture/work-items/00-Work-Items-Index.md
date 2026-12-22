---
title: Work items of all milestones
tags:
  - work-items
  - index
area: work-items
status: active
contentType: Landing
---

# Work items of all milestones

This folder traces the work of every milestone as single work items. Each item is a note with its scope, the checks that complete it, the shortcuts that do not count and a record with evidence. A milestone closes when all of its items are verified. [work-item-conventions](work-item-conventions.md) defines the fields, the status values and the verification.

## Progress

The table is generated from the item notes; each row links to the ledger of a milestone or workstream.

<!-- progress:start -->
| Ledger | Items | Open | Started | Done | Verified | Dropped |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| [m0-work-items](m0/m0-work-items.md) | 8 | 8 | 0 | 0 | 0 | 0 |
| [m1-work-items](m1/m1-work-items.md) | 8 | 8 | 0 | 0 | 0 | 0 |
| [m2-work-items](m2/m2-work-items.md) | 9 | 9 | 0 | 0 | 0 | 0 |
| [m3-work-items](m3/m3-work-items.md) | 6 | 6 | 0 | 0 | 0 | 0 |
| [m4-work-items](m4/m4-work-items.md) | 7 | 7 | 0 | 0 | 0 | 0 |
| [m5-work-items](m5/m5-work-items.md) | 6 | 6 | 0 | 0 | 0 | 0 |
| [m6-work-items](m6/m6-work-items.md) | 8 | 8 | 0 | 0 | 0 | 0 |
| [m7-work-items](m7/m7-work-items.md) | 8 | 8 | 0 | 0 | 0 | 0 |
| [m8-work-items](m8/m8-work-items.md) | 6 | 6 | 0 | 0 | 0 | 0 |
| [h0-work-items](h0/h0-work-items.md) | 12 | 12 | 0 | 0 | 0 | 0 |
| [h1-work-items](h1/h1-work-items.md) | 8 | 8 | 0 | 0 | 0 | 0 |
| [h2-work-items](h2/h2-work-items.md) | 11 | 11 | 0 | 0 | 0 | 0 |
| [h3-work-items](h3/h3-work-items.md) | 6 | 6 | 0 | 0 | 0 | 0 |
| [h4-work-items](h4/h4-work-items.md) | 9 | 9 | 0 | 0 | 0 | 0 |
| [h5-work-items](h5/h5-work-items.md) | 10 | 10 | 0 | 0 | 0 | 0 |
| [h6-work-items](h6/h6-work-items.md) | 9 | 9 | 0 | 0 | 0 | 0 |
| [h7-work-items](h7/h7-work-items.md) | 11 | 11 | 0 | 0 | 0 | 0 |
| [h8-work-items](h8/h8-work-items.md) | 7 | 7 | 0 | 0 | 0 | 0 |
| [hp-work-items](hp/hp-work-items.md) | 17 | 17 | 0 | 0 | 0 | 0 |
| [c1-work-items](c1/c1-work-items.md) | 5 | 5 | 0 | 0 | 0 | 0 |
| [c2-work-items](c2/c2-work-items.md) | 10 | 10 | 0 | 0 | 0 | 0 |
| [c3-work-items](c3/c3-work-items.md) | 10 | 10 | 0 | 0 | 0 | 0 |
| [c4-work-items](c4/c4-work-items.md) | 8 | 8 | 0 | 0 | 0 | 0 |
| [c5-work-items](c5/c5-work-items.md) | 11 | 11 | 0 | 0 | 0 | 0 |
| [c6-work-items](c6/c6-work-items.md) | 6 | 6 | 0 | 0 | 0 | 0 |
| **All** | 216 | 216 | 0 | 0 | 0 | 0 |
<!-- progress:end -->

## How the parts fit together

Four kinds of notes describe the same work at different levels.

| Note | Answers | Where |
| --- | --- | --- |
| Milestone note | What a milestone delivers and which gates close it | The plan folders, see [00-Architecture-Index](../00-Architecture-Index.md) |
| Ledger | Which work items a milestone has and where each stands | One per milestone or workstream, linked in the table above |
| Work item | What one deliverable covers, what completes it and what the verification found | The folder of its ledger |
| Roadmap entry | Which pull request delivers the items | [00-Roadmap-Index](../roadmap/00-Roadmap-Index.md); [work-items-by-roadmap-entry](work-items-by-roadmap-entry.md) lists the items per entry |

The ledgers `M0` to `M8` belong to the image pipeline plan and `H0` to `H8` to the headless core plan. `HP` is the core driver plugin prework on 3.x. `C1` to `C6` are the workstreams of the code health plan, whose items are done inside the headless milestones.

## Working with an item

An item moves through 4 steps.

1. **Start**: set the status to Started when work on the roadmap entry begins
2. **Finish**: when the pull request is merged, write its link into the record and set the status to Done
3. **Verify**: follow the 5 steps in [work-item-conventions](work-item-conventions.md), write the evidence per check and set the status to Verified
4. **Update the tables**: run `work-items/tool/Update-WorkItemProgress.ps1`, which also reports an item whose record does not support its status

The last item of each milestone ledger is the exit report. It checks the exit gates of the milestone again on the merged line, so a milestone is not closed from the claims of its pull requests.
