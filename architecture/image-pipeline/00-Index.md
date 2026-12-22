---
title: NINA image pipeline redesign
tags:
  - index
  - moc
area: index
status: active
contentType: Landing
---

# NINA image pipeline redesign

This vault records why NINA's image pipeline is slow per frame, what structure causes it and how to rebuild it on the version 4 line. It holds the measured evidence, the current-state analysis, the decisions, the target design and 9 milestones. No production code has changed. The direction is fixed by 29 recorded decisions, 26 of them in force, and no owner decision blocks a milestone.

Version 4 is a long-running major line that may break plugin-facing interfaces and keeps a tested migration for user data. The shared strategy is in [version-4-strategy](../version-4-strategy.md), and the plan for platform-neutral core libraries is in [00-Headless-Index](../headless-core/00-Headless-Index.md).

## The finding in four sentences

One 26 MP frame takes 470 ms from exposure to exposure at 0.1s exposure time, and the file write is 99 ms of that. The save waits for display and analysis, analysis runs on UI bitmaps through an unmaintained general-purpose library, and every consumer starts again from the full-resolution image. Star detection alone is 347 ms and 91% of sampled allocation. The redesign moves pixel work into a public, platform-neutral core, makes NINA v2 the only built-in detector, takes the screen off the save path and replaces every contract member that needs WPF, GDI+ or Accord types.

## Start here

Pick the entry that matches your purpose:

| You want to | Read |
| --- | --- |
| Understand the problem in 10 minutes | [structural-causes](02-current-state/structural-causes.md), then [target-architecture](04-target-design/target-architecture.md) |
| Check a number | [where-frame-time-goes](01-evidence/where-frame-time-goes.md), [allocation-gc-and-heap-findings](01-evidence/allocation-gc-and-heap-findings.md) |
| See what is decided and what is not | [decision-log](03-decisions/decision-log.md), [open-questions](06-open-items/open-questions.md) |
| Know what changes for your plugin in version 4 | [plugin-compatibility-rules](04-target-design/plugin-compatibility-rules.md), [events-and-plugin-fan-out](04-target-design/events-and-plugin-fan-out.md) |
| Plan the work | [roadmap](05-milestones/roadmap.md) |
| Repeat the measurement | [how-the-baseline-was-measured](01-evidence/how-the-baseline-was-measured.md) |

## Evidence

What was measured, how and what it shows:

- [how-the-baseline-was-measured](01-evidence/how-the-baseline-was-measured.md): tools, configuration, limits of the capture
- [where-frame-time-goes](01-evidence/where-frame-time-goes.md): wall-clock and thread time per stage and per method
- [allocation-gc-and-heap-findings](01-evidence/allocation-gc-and-heap-findings.md): allocation by method, garbage collections, heap growth
- [prior-star-detection-work](01-evidence/prior-star-detection-work.md): the v1 audit and the NINA v2 detector on its branch

Raw reports are in `01-evidence/raw`. The capture script and the analyzer source are in `01-evidence/tools`. The binary trace and heap dumps are not in the vault.

## Current state

How the pipeline works today, with line citations:

- [frame-lifecycle-today](02-current-state/frame-lifecycle-today.md): one frame from the driver to the last handler
- [structural-causes](02-current-state/structural-causes.md): the 4 causes behind the measured costs
- [plugin-facing-contracts](02-current-state/plugin-facing-contracts.md): every contract a plugin implements or consumes
- [camera-buffer-paths](02-current-state/camera-buffer-paths.md): allocations and copies per camera family
- [accord-usage-inventory](02-current-state/accord-usage-inventory.md): every use of Accord in host code and in plugins
- [wpf-and-gdi-reach](02-current-state/wpf-and-gdi-reach.md): how far WPF reaches into the image libraries

## Decisions

- [decision-log](03-decisions/decision-log.md): 29 decisions with their status, the version 4 direction in D20 to D24, the second round in D25 to D29 and the facts the owner stated

## Target design

How the pipeline is structured after the redesign:

- [target-architecture](04-target-design/target-architecture.md): the 4 layers and the frame flow
- [pixel-core](04-target-design/pixel-core.md): the public, platform-neutral library, its goals, rules and modules
- [star-detection-in-the-pixel-core](04-target-design/star-detection-in-the-pixel-core.md): NINA v2 in the core, the one detector contract, the validation gates and how NINA v1 leaves
- [frame-pipeline-orchestration](04-target-design/frame-pipeline-orchestration.md): stage order, concurrency and the version 4 entry points
- [save-path-and-file-formats](04-target-design/save-path-and-file-formats.md): the wait rule and the block-wise FITS writer
- [display-and-ui-thread](04-target-design/display-and-ui-thread.md): viewport rendering, thumbnails and history updates
- [events-and-plugin-fan-out](04-target-design/events-and-plugin-fan-out.md): event delivery and the neutral payloads
- [memory-and-buffer-ownership](04-target-design/memory-and-buffer-ownership.md): who owns pixel memory, the frame pool, leases, the lifetime rule and the forced collection
- [plugin-compatibility-rules](04-target-design/plugin-compatibility-rules.md): what version 4 removes, what replaces it, the 6 rules for version 4 contracts, 2 rules for plugin code and the stability rule from version 4.0 on
- [accord-removal-stages](04-target-design/accord-removal-stages.md): the 2 stages that end the Accord dependency

## Milestones

- [roadmap](05-milestones/roadmap.md): order, gates and who gains from which milestone
- [m0-safety-net-and-baselines](05-milestones/m0-safety-net-and-baselines.md)
- [m1-pixel-core-assembly-and-primitives](05-milestones/m1-pixel-core-assembly-and-primitives.md)
- [m2-star-detection-in-the-pixel-core](05-milestones/m2-star-detection-in-the-pixel-core.md)
- [m3-array-native-render-stretch-and-debayer](05-milestones/m3-array-native-render-stretch-and-debayer.md)
- [m4-frame-pipeline-and-save-decoupling](05-milestones/m4-frame-pipeline-and-save-decoupling.md)
- [m5-display-proxy-and-ui-thread](05-milestones/m5-display-proxy-and-ui-thread.md)
- [m6-event-fan-out-and-neutral-contracts](05-milestones/m6-event-fan-out-and-neutral-contracts.md)
- [m7-accord-imaging-fork-removal](05-milestones/m7-accord-imaging-fork-removal.md)
- [m8-version-4-release-gates](05-milestones/m8-version-4-release-gates.md)

## Open items

- [open-questions](06-open-items/open-questions.md): what the second decision round closed, design details, contract rules, unverified inferences, measurement gaps
- [risks](06-open-items/risks.md): 12 risks with containment and signal

## Conventions

- [architecture-style-guide](../architecture-style-guide.md): voice, structure, grounding and formatting rules for every note in the architecture vault
- [writing-style-guide](_meta/writing-style-guide.md): identifiers and grounding sources specific to this plan
- [glossary](_meta/glossary.md): terms as this vault uses them

Four conventions matter when you read a note:

- **Citations**: `path:line` references are relative to the repository root and were valid on `develop` at commit `d85f0ca44`, which is 3.x code
- **Versions**: "3.x" means the current release line and its code; "version 4" means the line this redesign happens on
- **Branch citations**: `experiments/star-detection-v2:path` refers to a file on that branch, not on `develop`
- **Status**: `draft` means proposed; `active` means maintained as the current record
