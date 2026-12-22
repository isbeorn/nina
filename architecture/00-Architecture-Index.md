---
title: NINA architecture plans
tags:
  - index
  - version-4
area: index
status: active
contentType: Landing
---

# NINA architecture plans

This vault holds the plans for NINA version 4. Three plans share one strategy: the image pipeline redesign, the headless core and code health. Start with the strategy, then open the plan you need. The roadmap board tracks the work of all plans as pull-request-sized entries. Every note follows one style guide.

## Shared notes

- [version-4-roadmap](version-4-roadmap.md): the public roadmap for users, plugin authors and contributors, with the progress of all entries
- [version-4-strategy](version-4-strategy.md): the ground rules of version 4: what may change, the 2 lines, the shared order and the release gates
- [proposals-for-the-owner](proposals-for-the-owner.md): proposals for the owner; none is open, and the answers to the closed ones are listed
- [architecture-style-guide](architecture-style-guide.md): writing rules, identifiers and checks for every note in this vault
- [published-plugin-usage-scan](plugin-usage-scan/published-plugin-usage-scan.md): what the 127 published plugins reference in the NINA assemblies, with the count of plugins per planned change
- [00-Roadmap-Index](roadmap/00-Roadmap-Index.md): the board that tracks all work as entries of one pull request each, split into prework on 3.x and the version 4 line
- [00-Work-Items-Index](work-items/00-Work-Items-Index.md): the work items of every milestone, one note each, with completion checks, evidence and the progress per milestone

## Plans

| Plan | Entry page | Decisions | Roadmap |
| --- | --- | --- | --- |
| Image pipeline redesign | [00-Index](image-pipeline/00-Index.md) | [decision-log](image-pipeline/03-decisions/decision-log.md) | [roadmap](image-pipeline/05-milestones/roadmap.md) |
| Headless core | [00-Headless-Index](headless-core/00-Headless-Index.md) | [headless-decision-log](headless-core/02-decisions/headless-decision-log.md) | [headless-roadmap](headless-core/04-milestones/headless-roadmap.md) |
| Code health | [00-Code-Health-Index](code-health/00-Code-Health-Index.md) | [code-health-decision-log](code-health/02-decisions/code-health-decision-log.md) | [code-health-roadmap](code-health/04-milestones/code-health-roadmap.md) |

## How the plans relate

The image pipeline plan replaces how frames are processed, displayed and handed to plugins, and creates `NINA.PixelCore`. The headless core plan removes Windows and WPF dependencies from every package up to `NINA.Plugin`. Both change `NINA.Image` and the application layer, so their milestones are ordered together in [version-4-strategy](version-4-strategy.md). The code health plan surveys the whole solution for outdated code, wrong async use and swallowed failures, sets the rules that replace them and enables nullable reference types. It has no milestones of its own: its work is done in the headless milestone that opens the affected project.
