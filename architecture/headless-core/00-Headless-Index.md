---
title: NINA headless core plan
tags:
  - index
  - headless
  - version-4
area: index
status: active
contentType: Landing
---

# NINA headless core plan

This vault plans how every NINA package up to and including `NINA.Plugin` loses its Windows and WPF dependencies. The work happens on version 4, a long-running major line that may break plugin interfaces and must migrate user data. The goal is proven when the test suite and one simulated imaging sequence run on Linux in continuous integration. The WPF application stays the product; the plan builds no new host and no new UI.

## The plan in 8 statements

- **Today**: 10 of 13 packaged projects target `net10.0-windows`, and every one of them compiles WPF
- **Boundary**: `NINA.Core` through `NINA.Plugin` become headless; views move into a Windows layer and Windows-only drivers into core plugins
- **Method**: seams for what code needs from a UI, neutral types for values, platform services for the operating system
- **Line**: version 4 on `develop` after 3.x moves to a release branch; no compatibility layer for 3.x contracts
- **Plugins**: a new `4.0.0` plugin folder; every plugin is rebuilt from a published guide
- **User data**: profiles, settings and the database are copied from 3.x and migrated; sequence files are shared by both versions
- **Settings**: `Properties.Settings` is replaced by a settings store that is safe for concurrent use
- **Proof**: a Linux job in CI with the headless tests and a simulated sequence

[version-4-strategy](../version-4-strategy.md) describes the rules this plan shares with the image pipeline plan, which starts at [00-Index](../image-pipeline/00-Index.md).

## Where to start

Read in this order for the full picture:

1. [headless-decision-log](02-decisions/headless-decision-log.md) for what is decided and what waits for an answer
2. [windows-dependency-classes](01-current-state/windows-dependency-classes.md) for the 8 kinds of dependency and their remedies
3. [target-package-layout](03-target-design/target-package-layout.md) for the assemblies of version 4
4. [headless-roadmap](04-milestones/headless-roadmap.md) for the order of work

## Current state

What the code depends on today, with counts and file locations:

- [project-graph-and-targets](01-current-state/project-graph-and-targets.md): projects, target frameworks and references
- [windows-dependency-classes](01-current-state/windows-dependency-classes.md): the classification used everywhere in this vault
- [foundation-libraries-inventory](01-current-state/foundation-libraries-inventory.md): `NINA.Core`, `NINA.Profile`, `NINA.Astrometry`
- [equipment-and-solver-inventory](01-current-state/equipment-and-solver-inventory.md): drivers, native libraries and plate solvers
- [application-layer-inventory](01-current-state/application-layer-inventory.md): `NINA.WPF.Base`
- [sequencer-inventory](01-current-state/sequencer-inventory.md): engine and editor
- [plugin-system-inventory](01-current-state/plugin-system-inventory.md): loader and contracts
- [persisted-and-public-wpf-types](01-current-state/persisted-and-public-wpf-types.md): WPF types in user files and in plugin-facing signatures
- [tests-and-ci-today](01-current-state/tests-and-ci-today.md): how tests and CI are bound to Windows
- [avalonia-experiment-findings](01-current-state/avalonia-experiment-findings.md): what the experiment branch shows

## Decisions

- [headless-decision-log](02-decisions/headless-decision-log.md): 37 accepted decisions

## Target design

How version 4 is built:

- [target-package-layout](03-target-design/target-package-layout.md): headless assemblies and the Windows layer
- [ui-seams](03-target-design/ui-seams.md): UI thread, commands, notifications, prompts, dialogs, icons
- [neutral-value-types](03-target-design/neutral-value-types.md): colors, points, images
- [platform-services-and-native-libraries](03-target-design/platform-services-and-native-libraries.md): operating-system services, native loading, paths
- [device-model](03-target-design/device-model.md): owner, states and worker of a device connection
- [equipment-driver-packaging](03-target-design/equipment-driver-packaging.md): portable drivers and core plugins for Windows drivers
- [headless-application-layer](03-target-design/headless-application-layer.md): mediators, view models and composition
- [headless-sequencer](03-target-design/headless-sequencer.md): engine without WPF
- [unknown-entity-preservation](03-target-design/unknown-entity-preservation.md): how a save keeps instructions the application does not know
- [headless-plugin-system](03-target-design/headless-plugin-system.md): loading plugins without a UI
- [plugin-contract-surface](03-target-design/plugin-contract-surface.md): which types are contracts, how they may change and which assembly copy loads
- [plugin-ui-contributions](03-target-design/plugin-ui-contributions.md): how plugins contribute views on Windows, and what another UI platform would need
- [user-data-migration](03-target-design/user-data-migration.md): copy and migrate from 3.x
- [settings-store](03-target-design/settings-store.md): the replacement for `Properties.Settings`
- [upgrade-from-3x](03-target-design/upgrade-from-3x.md): how the update from 3.x to version 4 works, and the way back
- [replaceable-clock](03-target-design/replaceable-clock.md): one injected clock for time, waits and timers
- [cleanup-candidates](03-target-design/cleanup-candidates.md): outdated patterns version 4 can replace
- [what-changes-for-plugin-authors](03-target-design/what-changes-for-plugin-authors.md): outline of the guide
- [enforcement-and-linux-ci](03-target-design/enforcement-and-linux-ci.md): analyzers, test projects and the Linux job
- [ui-smoke-tests](03-target-design/ui-smoke-tests.md): a FlaUI suite that drives the running WPF application, started on 3.3

## Milestones

- [headless-roadmap](04-milestones/headless-roadmap.md): order, dependencies and parallel work
- [core-driver-plugins-in-3x](04-milestones/core-driver-plugins-in-3x.md): prework on the 3.x line
- [h0-guardrails-fixtures-and-spikes](04-milestones/h0-guardrails-fixtures-and-spikes.md)
- [h1-user-data-migration-and-settings-store](04-milestones/h1-user-data-migration-and-settings-store.md)
- [h2-foundation-libraries](04-milestones/h2-foundation-libraries.md)
- [h3-image-library](04-milestones/h3-image-library.md)
- [h4-equipment-and-solvers](04-milestones/h4-equipment-and-solvers.md)
- [h5-application-layer](04-milestones/h5-application-layer.md)
- [h6-sequencer](04-milestones/h6-sequencer.md)
- [h7-plugin-system](04-milestones/h7-plugin-system.md)
- [h8-release-gate](04-milestones/h8-release-gate.md)

## Open items

- [headless-open-questions](05-open-items/headless-open-questions.md): undecided, unverified and unmeasured points
- [headless-risks](05-open-items/headless-risks.md): 15 active risks with their limits

## About this vault

- [architecture-style-guide](../architecture-style-guide.md): writing rules for every note in the architecture vault
- [headless-style-guide](_meta/headless-style-guide.md): identifiers and grounding sources specific to this plan
- [headless-glossary](_meta/headless-glossary.md): terms

Counts in this vault were taken on branch `stefan/pixelcore` at commit `d85f0ca44` (version 3.3.0.1074).
