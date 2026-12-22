---
title: Roadmap from Windows-only libraries to a headless core in version 4
tags:
  - milestones
  - roadmap
area: milestones
status: active
contentType: Conceptual
---

# Roadmap from Windows-only libraries to a headless core in version 4

Nine milestones lead to the goal, after one piece of prework on 3.x that turns the Windows drivers into core plugins. H0 runs on a feature branch before `develop` becomes version 4 and changes no behavior. H1 opens the version 4 line with its data location, migration and settings store. H2 to H7 convert the packages from the bottom of the reference chain to the top. H8 is the release gate. Each milestone leaves the WPF application working and the Linux job green for everything converted so far.

## The milestones

| Milestone | Result | Depends on |
| --- | --- | --- |
| [core-driver-plugins-in-3x](core-driver-plugins-in-3x.md) | Every Windows driver family is a bundled core plugin | Nothing; runs on 3.x |
| [h0-guardrails-fixtures-and-spikes](h0-guardrails-fixtures-and-spikes.md) | Dependency report, migration corpus, API baseline, Linux spikes | Nothing |
| [h1-user-data-migration-and-settings-store](h1-user-data-migration-and-settings-store.md) | Version 4 data root, plugin folder `4.0.0`, migration framework, settings store | H0; `develop` is version 4 |
| [h2-foundation-libraries](h2-foundation-libraries.md) | `NINA.Core`, `NINA.Profile` and `NINA.Astrometry` target `net10.0`; seams and neutral types exist; Linux job starts | H1 |
| [h3-image-library](h3-image-library.md) | `NINA.Image` and `NINA.MGEN` target `net10.0` and drop GDI+ | H2; bitmap-free image contracts from the image pipeline plan |
| [h4-equipment-and-solvers](h4-equipment-and-solvers.md) | `NINA.Equipment` and `NINA.PlateSolving` target `net10.0`; core plugins run on the version 4 contracts | H3 |
| [h5-application-layer](h5-application-layer.md) | `NINA.Application` exists; the Linux test composes application mediators | H4 |
| [h6-sequencer](h6-sequencer.md) | `NINA.Sequencer` targets `net10.0`; views in `NINA.Sequencer.WPF` | H5 |
| [h7-plugin-system](h7-plugin-system.md) | `NINA.Plugin` and `NINA.Composition` target `net10.0`; plugin packages and guide published | H6 |
| [h8-release-gate](h8-release-gate.md) | All gates for a stable version 4 hold on the headless side | H7 |

## Why this order

The order follows the reference chain, because a project cannot target `net10.0` while a project it references targets `net10.0-windows`.

Two deviations from a pure bottom-up order are deliberate:

- **Data migration first**: H1 comes before any library conversion, so that every later format change has a place to put its migration step and a corpus to test it
- **Seams with the foundation**: the seams are built in H2 and used by every later milestone; there is no separate preparation phase, because version 4 needs no compatibility period

## What can run in parallel

Three pieces of work do not wait for the chain:

- **The pixel core** of the image pipeline plan needs nothing from this plan and starts when the line opens
- **Native library builds for Linux** start in H0 and are needed from H2
- **Core driver plugins** are built on 3.x before the line opens, see [core-driver-plugins-in-3x](core-driver-plugins-in-3x.md)

Inside a milestone, UI-only files can move to the Windows layer at any time, since a move changes no behavior.

## How this plan and the image pipeline plan share the line

[version-4-strategy](../../version-4-strategy.md) holds the shared order. Two points matter here:

- **H3 waits for the image contracts**: `NINA.Image` cannot drop WPF until the image pipeline plan has removed bitmaps from its contracts (its milestones M6 and M7)
- **Both plans edit the same files**: `NINA.Image` and `NINA.WPF.Base` are reworked by both, so their milestones are scheduled together, not side by side on separate branches

## What plugin authors get and when

Preview packages follow the contracts, not the calendar:

| After | Authors can port |
| --- | --- |
| H1 | Settings, to the settings store |
| H4 | Device and solver providers |
| H6 | Sequence entities and their templates |
| H7 | Everything; the guide is complete |

Between H1 and H7, version 4 nightly builds run with few or no plugins. Risk HR1 in [headless-risks](../05-open-items/headless-risks.md) covers that period.

## How progress is measured

Each milestone reports 4 numbers from the tooling in [enforcement-and-linux-ci](../03-target-design/enforcement-and-linux-ci.md):

- **Projects without a Windows target**: 3 of 13 packaged projects today, all on `netstandard2.0`
- **Windows dependencies per project**: from the dependency report
- **Tests in the headless suite**: 0 today
- **Migration corpus**: files that pass

The pull requests behind each milestone are tracked as entries on the board in [00-Roadmap-Index](../../roadmap/00-Roadmap-Index.md). The work items of each milestone, with their completion checks and evidence, are in [00-Work-Items-Index](../../work-items/00-Work-Items-Index.md).

## What this roadmap does not contain

Three things are outside the plan, by decision HD4 in [headless-decision-log](../02-decisions/headless-decision-log.md):

- **A headless host**: a console or service application
- **A cross-platform UI**
- **Real equipment on Linux or macOS**

The roadmap also has no dates. The owner decides when the 3.x line is released and `develop` becomes version 4.
