---
title: Conventions specific to the code health plan
tags:
  - meta
  - style-guide
  - obsidian
area: meta
status: active
contentType: Reference
---

# Conventions specific to the code health plan

The writing rules for this plan are in [architecture-style-guide](../../architecture-style-guide.md), which covers every note under `architecture/`. This page adds only what is specific to the code health plan: its identifiers, how a finding is written and where its claims are grounded.

## Identifiers

Identifiers of this plan have the prefix `C`:

- **Decisions**: `CD1`, `CD2` and so on, recorded in [code-health-decision-log](../02-decisions/code-health-decision-log.md)
- **Workstreams**: `C1` to `C6`, listed in [code-health-roadmap](../04-milestones/code-health-roadmap.md); the plan has workstreams and no milestones of its own, because its work is done inside the headless milestones `H0` to `H8`
- **Risks**: `CR1`, `CR2` and so on, in [code-health-risks](../05-open-items/code-health-risks.md)
- **Other plans**: `HD`, `H` and `HR` identifiers mean the headless core plan; `D`, `M` and `R` mean the image pipeline plan

## How a finding is written

A finding names a place, what the code does there and what follows from it:

- **Location**: a repository path with a line number
- **Fact**: what the code does, in one sentence
- **Consequence**: what a user or a sequence can observe
- **Confidence**: read in the source, or a candidate from a search that nobody read yet

A finding from a static search is a candidate until someone read the code. A performance finding stays a candidate until a measurement confirms it.

## Where claims are grounded

Three notes hold the sources that other notes cite:

- **Method and counts**: [code-health-survey-method](../01-findings/code-health-survey-method.md) lists the search patterns and the scope behind every count
- **Unverified points**: [code-health-open-questions](../05-open-items/code-health-open-questions.md)
- **Shared terms**: [headless-glossary](../../headless-core/_meta/headless-glossary.md) for version 4 terms

Counts were taken on branch `stefan/nina-v4-architecture` at commit `d85f0ca44` (version 3.3.0.1074).

## Note names

Notes of this plan have names that do not collide with the other plans. Generic names have the prefix `code-health-`.
