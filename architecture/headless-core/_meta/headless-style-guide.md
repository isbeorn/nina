---
title: Conventions specific to the headless core plan
tags:
  - meta
  - style-guide
  - obsidian
area: meta
status: active
contentType: Reference
---

# Conventions specific to the headless core plan

The writing rules for this plan are in [architecture-style-guide](../../architecture-style-guide.md), which covers every note under `architecture/`. This page adds only what is specific to the headless core plan: its identifiers and where its claims are grounded.

## Identifiers

Identifiers of this plan have the prefix `H`:

- **Decisions**: `HD1`, `HD2` and so on, recorded in [headless-decision-log](../02-decisions/headless-decision-log.md)
- **Milestones**: `H0` to `H8`, listed in [headless-roadmap](../04-milestones/headless-roadmap.md)
- **Risks**: `HR1`, `HR2` and so on, in [headless-risks](../05-open-items/headless-risks.md)
- **Former proposals**: `HP1` to `HP5` were answered on 2026-12-20 and are not used any more; the answers are in HD10 to HD17
- **Image pipeline references**: `D`, `M` and `R` identifiers always mean the image pipeline plan

## Where claims are grounded

Three notes hold the sources that other notes cite:

- **Counts**: [windows-dependency-classes](../01-current-state/windows-dependency-classes.md) lists the search patterns behind every file and call-site count
- **Inferences and unverified expectations**: [headless-open-questions](../05-open-items/headless-open-questions.md)
- **Terms**: [headless-glossary](headless-glossary.md)

Counts were taken on branch `stefan/pixelcore` at commit `d85f0ca44` (version 3.3.0.1074).

## Note names

Notes of this plan have names that do not collide with the image pipeline plan. Generic names have the prefix `headless-`, and milestone notes start with `h0-` to `h8-`.
