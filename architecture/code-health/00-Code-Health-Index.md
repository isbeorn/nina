---
title: NINA code health plan
tags:
  - index
  - code-health
  - version-4
area: index
status: active
contentType: Landing
---

# NINA code health plan

This vault plans how version 4 removes what is outdated or wrong in pattern across the solution: failures that a sequence never sees, async code that blocks or loses exceptions, references without null checks by the compiler, and code that exists only for history. It starts from a survey of the source and ends in rules, analyzers and tests that keep the result. The work has no milestones of its own; it is done inside the milestones of the headless core plan.

## The plan in 8 statements

- **Failures**: a sequence can continue after a failed slew, focuser move, filter change, dither, meridian flip or image save, because operations return a value that instructions do not read
- **Rule for failures**: an operation that did not reach its state throws a typed exception; only the boundary that handles a failure shows it; triggers get an error behavior, and the sequence shows a failure count
- **Async**: about 30 blocking waits, 23 `async void` handlers and about 58 discarded tasks trace back to 5 structural causes, 3 of them plugin-facing contracts
- **Rule for async**: device operations are async with a token, a device can be "not responding", plugin callbacks run on a background thread, and analyzers make the rules build errors
- **Nullable**: no packaged library has the feature on; every new assembly and every headless package enables project-wide nullable reference types with warnings as errors (CD3), while legacy Windows-only view and shell projects convert after 4.0
- **Outdated code**: 103 obsolete members, 3 MVVM stacks, 11 groups of compatibility paths and 6 unused items; version 4 ends with one MVVM stack, and sequence compatibility code stays
- **Optimization**: about 20 candidates outside the image pipeline, none measured; a measurement comes before each change
- **Method**: guard rails first, then one pass per project together with the headless work

[version-4-strategy](../version-4-strategy.md) has the rules all plans share. The other plans start at [00-Index](../image-pipeline/00-Index.md) and [00-Headless-Index](../headless-core/00-Headless-Index.md).

## Where to start

1. [code-health-decision-log](02-decisions/code-health-decision-log.md) for the 28 decisions
2. [failure-handling-findings](01-findings/failure-handling-findings.md) for the finding with the largest effect on unattended runs
3. [failure-handling-rules](03-target-rules/failure-handling-rules.md) and [async-and-threading-rules](03-target-rules/async-and-threading-rules.md) for the accepted rules
4. [code-health-roadmap](04-milestones/code-health-roadmap.md) for when each part happens
5. [code-health-open-questions](05-open-items/code-health-open-questions.md) for the details the decisions opened

## Findings

What the source does today, with locations:

- [code-health-survey-method](01-findings/code-health-survey-method.md): scope, search patterns, levels of confirmation and limits
- [failure-handling-findings](01-findings/failure-handling-findings.md): the engine's failure model, the result of 14 device operations, the cases with the largest effect
- [async-and-threading-findings](01-findings/async-and-threading-findings.md): counts, findings on the sequence and device paths, 5 structural causes
- [legacy-and-outdated-code-findings](01-findings/legacy-and-outdated-code-findings.md): obsolete members, MVVM stacks, compatibility paths, dependencies, unused code
- [optimization-candidates](01-findings/optimization-candidates.md): timers without a consumer, startup, sequencer, logging, data access

## Decisions

- [code-health-decision-log](02-decisions/code-health-decision-log.md): CD1 to CD3 set the goals (outdated code, failures, nullable); CD4 to CD15 answer the proposals from the survey; CD16 to CD28 settle the failure contract, the engine, the async contracts, the release gates and the split of `CoreUtil`

## Target rules

- [failure-handling-rules](03-target-rules/failure-handling-rules.md): severe and tolerable, rules for operations and callers, the 4 boundaries, changes to the sequence engine
- [async-and-threading-rules](03-target-rules/async-and-threading-rules.md): 10 rules, the device poller, vendor SDK calls, commands, analyzers
- [nullable-reference-types-plan](03-target-rules/nullable-reference-types-plan.md): order of projects, steps per project, rules for annotations

## Roadmap

- [code-health-roadmap](04-milestones/code-health-roadmap.md): 6 workstreams, what each does per headless milestone, 5 release gates and 4 reported goals

## Open items

- [code-health-open-questions](05-open-items/code-health-open-questions.md): 12 details opened by the decisions and 7 points that could not be verified
- [code-health-risks](05-open-items/code-health-risks.md): CR1 to CR12

## Conventions

- [code-health-style-guide](_meta/code-health-style-guide.md): identifiers and how a finding is written
- [architecture-style-guide](../architecture-style-guide.md): the writing rules for every note
