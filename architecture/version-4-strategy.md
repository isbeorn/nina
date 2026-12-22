---
title: Version 4 ground rules
tags:
  - strategy
  - version-4
  - migration
area: strategy
status: active
contentType: Reference
---

# Version 4 ground rules

These rules bind all 3 plans of version 4: the image pipeline, the headless core and code health. They state what version 4 may change, how the 2 lines run in parallel, why the plans share one order and what has to hold before the release. The reasons are in the decision logs, the public overview is [version-4-roadmap](version-4-roadmap.md) and the status of the work is on the board in [00-Roadmap-Index](roadmap/00-Roadmap-Index.md).

## Where each shared rule is decided

The project owner decided the shared rules. Each topic has one place that owns the decision and one that has the design:

| Topic | Decisions | Design |
| --- | --- | --- |
| The version 4 line, the 3.x release branch and freedom to break interfaces | HD5, HD6, HD12 | This page |
| User data, data folder and settings | HD7 to HD10, HD34 | [user-data-migration](headless-core/03-target-design/user-data-migration.md), [settings-store](headless-core/03-target-design/settings-store.md) |
| Upgrade of a 3.x installation | HD37 | [upgrade-from-3x](headless-core/03-target-design/upgrade-from-3x.md) |
| Shared sequence files | HD11 | [user-data-migration](headless-core/03-target-design/user-data-migration.md), [unknown-entity-preservation](headless-core/03-target-design/unknown-entity-preservation.md) |
| Drivers as core plugins | HD16, HD21, HD36 | [equipment-driver-packaging](headless-core/03-target-design/equipment-driver-packaging.md) |
| Clock for time, waits and timers | HD35 | [replaceable-clock](headless-core/03-target-design/replaceable-clock.md) |
| Plugins and their contracts after 4.0 | HD18 to HD20, HD32, HD33 | [what-changes-for-plugin-authors](headless-core/03-target-design/what-changes-for-plugin-authors.md), [plugin-contract-surface](headless-core/03-target-design/plugin-contract-surface.md) |
| Database, native libraries and image codecs | HD29 to HD31 | [platform-services-and-native-libraries](headless-core/03-target-design/platform-services-and-native-libraries.md) |
| Outdated code, failures and nullable reference types | CD1 to CD3, CD27, CD28 | [code-health-roadmap](code-health/04-milestones/code-health-roadmap.md) |
| Image contracts and star detection | D20 to D24, D28, D29 | [target-architecture](image-pipeline/04-target-design/target-architecture.md) |

HD decisions are in [headless-decision-log](headless-core/02-decisions/headless-decision-log.md), CD decisions in [code-health-decision-log](code-health/02-decisions/code-health-decision-log.md) and D decisions in [decision-log](image-pipeline/03-decisions/decision-log.md).

## What version 4 may change and what it may not

The freedom is wide and has hard edges at user data, sequence files and output files:

| Area | Rule in version 4 |
| --- | --- |
| Plugin-facing interfaces, base classes, events | Free to change or remove until 4.0; documented in the guide for plugin authors |
| Assemblies, packages, namespaces | Free to change; changed where it serves the design, kept where nothing is gained |
| Internal patterns | Outdated ones are replaced, not wrapped |
| Behavior on failure | An operation that failed reports it; a sequence that continued after a hidden failure no longer does so unnoticed |
| Plugin binaries | None from 3.x is loaded; every plugin is rebuilt |
| Profiles, settings, database | Profiles stay XML (HD34), and settings and database may change; every 3.x file must migrate through a tested path |
| Sequences, templates, targets | Format stays; files open in both versions |
| Plugin settings stored by 3.x | Offered to the rebuilt plugin for import |
| Saved image files | Content and headers stay what a 3.x user expects; the image pipeline plan gates FITS output by file hash |
| 3.x installation | Upgraded in place, like by every earlier version |
| 3.x profiles, settings, database and plugin folder | Never modified; they are the way back |

## Two lines in parallel

During the version 4 line, 3.x receives fixes and small features on its release branch and version 4 receives all rework. Five consequences follow:

- **No transition code**: no plan writes adapters, lazy fallbacks or deprecation markers for 3.x contracts
- **Double work for 3.x features**: a feature added to 3.x is built again in the restructured version 4 code; it merges into 3.x only together with its version 4 counterpart or a tracked item (HD12)
- **A period with few plugins**: version 4 nightly builds load only plugins that were rebuilt for it
- **One installation per user**: version 4 replaces 3.x through the normal update (HD37), so no version 4 nightly is published before the upgrade and the migration work (V65)
- **Shared files constrain entities**: an entity cannot change its stored names in version 4

The third point is the main cost of the line. Preview packages and the guide for plugin authors come early to shorten that period, and selected plugins are ported informally during the nightly phase (HD20). The core driver plugins are ported with the line, so every device works from the first version 4 nightly.

## Why the plans share one order

The image pipeline and headless core plans change the same libraries. Two couplings fix the order between them:

- **`NINA.Image` becomes platform-neutral only after the image contracts are free of bitmaps**, so the headless plan's image milestone follows the image pipeline's contract work
- **The pixel core needs nothing from the headless plan**, so it can start as soon as the line opens

The code health plan adds no stage. Its workstreams do their work for a project in the headless milestone that opens that project, so a file is changed once for all plans.

## What has to be true before version 4 is released

Version 4 is released as stable when 5 groups of gates hold:

- **Headless**: no package inside the boundary has a Windows target, and the test suite and the simulated sequence pass on Linux in CI
- **Image pipeline**: the performance gates hold and NINA v2 is validated on real data
- **User data and files**: the migration corpus passes, an upgrade from 3.x works through the update check and leaves the 3.x data unchanged, and the sequence file round trip passes
- **Plugin authors**: the guide is complete and the public API baseline for 4.x is recorded
- **Code health**: nullable reference types are on project-wide with warnings as errors in all new assemblies and all headless packages (legacy Windows-only view and shell projects `NINA`, `NINA.WPF.Base` and `NINA.CustomControlLibrary` deferred past 4.0 and reported per CD3), the pinned threading analyzer rules (excluding `VSTHRD200`) are errors inside the headless boundary (CD15), one MVVM stack remains with MVVM Light and NINA's handwritten command classes removed (`BaseINPC` kept as a thin `ObservableObject` wrapper and explicit `NotifyCanExecuteChanged` and command error handling used per CD10), every optimization candidate has a measurement and a decision and a simulated night with injected failures reports each one

No number of ported plugins is a gate. Four code health outcomes are reported goals and not release gates (CD27): legacy Windows view and shell nullable conversion, failure tests per device operation, removal of obsolete members and the catch-rule count, see [code-health-roadmap](code-health/04-milestones/code-health-roadmap.md).
