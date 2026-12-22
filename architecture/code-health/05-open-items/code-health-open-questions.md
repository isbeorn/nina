---
title: Open questions of the code health plan
tags:
  - open-items
  - questions
  - code-health
area: open-items
status: active
contentType: Reference
---

# Open questions of the code health plan

The owner answered the 12 proposals from the survey on 2026-12-20; the answers are decisions CD4 to CD15 in [code-health-decision-log](../02-decisions/code-health-decision-log.md). The 4 rule sets were settled the same day as CD16 to CD27, and on 2026-12-21 the owner added CD28 and revised or clarified CD3, CD8, CD10, CD15, CD21 and CD27. Twelve details follow from the decisions and need an answer during the named work, and 7 points could not be verified by reading code (an eighth point on single-use public types was answered by [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md)).

## Details opened by the decisions

| Detail | From | Needed for |
| --- | --- | --- |
| Where is the save failure setting stored, and what does 3.x do with a sequence file that has it? | CD5, HD11 | [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md) |
| How does a sequence pause on a failure and resume? The engine has no such state today | CD5 | [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md) |
| Which setting governs a failed autofocus inside the meridian flip? | CD6 | [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md) |
| Which default does each built-in trigger type get, and what does a plugin trigger get when it sets none? | CD20 | [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md) |
| How is an abandoned instruction kept from commanding a device when the behavior is "continue"? Proposed in [device-model](../../headless-core/03-target-design/device-model.md): the worker drops queued calls with a cancelled token | CD8 | [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md) |
| Which of the 19 obsolete sequencer members do stored files need? | CD11, HD11 | [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md) |
| What replaces each use of the Accord packages, and where do the reference values come from? | CD14 | [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md) |
| Which states count as safety-relevant beyond roof or shutter, cover and park? | CD19 | [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md) |
| Does a loop end on the first failed evaluation of a condition, or after a retry? Proposed in [device-model](../../headless-core/03-target-design/device-model.md): a condition reads the snapshot, so a single failed read is not a failed evaluation | CD21 | [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md) |
| How does "not responding" appear in the device info contracts, what does an instruction do while a device is in that state, and after which number of failed reads is it disconnected? The first two are proposed in [device-model](../../headless-core/03-target-design/device-model.md); the number is open | CD24 | [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md) |
| Which driver families are exceptions to the worker per device? For stop calls, a hardware test per family decides (CD25) | CD25 | [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md) |
| Where does the failure summary of a sequence appear, and is it stored with the run? | CD22 | [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md) |

## Points that could not be verified

Seven points need a measurement, a test or another source:

| Point | Why it matters | How to settle it |
| --- | --- | --- |
| Which thread ASCOM COM drivers need | Decides whether a worker per device needs a single-threaded apartment | A spike with 2 COM drivers in [h0-guardrails-fixtures-and-spikes](../../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md) |
| Whether each vendor SDK tolerates one dedicated thread | Decides the worker design per family | Checked per family in [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md) |
| On which thread plugin callbacks run today | A documented thread is a contract; plugins may assume the current one | Instrument the mediators and run the installed plugins |
| What existing sequences do when operations start to throw | Users with strict error behavior get aborts they did not get before | The simulated night with failures, run against a corpus of real sequences |
| Whether 105 subscriptions against 96 removals leak | A leak grows over a night | A heap snapshot after opening and closing 20 sequences |
| The cost of each optimization candidate | None is measured | The benchmarks of workstream `C1` |
| Maintenance state of the flagged packages | Taken from memory | A look at each package source before a decision |

## Points answered since the survey

One point from the original survey is resolved:

- **Single-use public types**: [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md) checked all 8 items flagged by the survey (7 named types plus the 9 request classes in `PHD2Methods.cs`). Published plugins reference 3 of the 8 (`ProgressFactory`, `SendCommandTypeEnum` and the `PHD2Methods.cs` request classes) and do not reference the other 5 (`AscomLogger`, `FloatRangeRule`, `GuideInfo`, `Hemisphere` and `MeridianCrossingAnnotationConverter`)

## What was read and what was not

[code-health-survey-method](../01-findings/code-health-survey-method.md) states the coverage. The parts with the least coverage are the vendor drivers, the parallel and conditional execution strategies and the application's own view models; findings there are more likely than in the parts that were read.
