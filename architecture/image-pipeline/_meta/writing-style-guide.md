---
title: Conventions specific to the image pipeline plan
tags:
  - meta
  - style-guide
  - obsidian
area: meta
status: active
contentType: Reference
---

# Conventions specific to the image pipeline plan

The writing rules for this plan are in [architecture-style-guide](../../architecture-style-guide.md), which covers every note under `architecture/`. This page adds only what is specific to the image pipeline plan: its identifiers and where its claims are grounded.

## Identifiers

Identifiers of this plan have no plan prefix, because it was the first plan in the vault:

- **Decisions**: `D1`, `D2` and so on, recorded in [decision-log](../03-decisions/decision-log.md)
- **Milestones**: `M0` to `M8`, listed in [roadmap](../05-milestones/roadmap.md)
- **Risks**: `R1`, `R2` and so on, in [risks](../06-open-items/risks.md)
- **Headless core references**: `HD`, `H` and `HR` identifiers always mean the headless core plan

## Where claims are grounded

Four sources hold what other notes cite:

- **Measured claims**: the capture described in [how-the-baseline-was-measured](../01-evidence/how-the-baseline-was-measured.md), or the named report file
- **Branch claims**: the branch and path, for example `experiments/star-detection-v2:NINA.Image/RAW_STAR_DETECTION_DESIGN.md`
- **Inferences and unverified expectations**: [open-questions](../06-open-items/open-questions.md)
- **Terms**: [glossary](glossary.md)

## Formatting specific to this plan

Two rules apply here beyond the shared guide:

- **Units**: a space and an uppercase unit for sizes and milliseconds (`52 MB`, `347 ms`), bare seconds (`120s`)
- **Language**: C# for code, because every surface in this plan is C#
