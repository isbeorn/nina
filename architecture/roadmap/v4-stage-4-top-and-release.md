---
title: Roadmap entries for version 4, stage 4, top and release
tags:
  - roadmap
  - version-4
  - stage-4
area: roadmap
status: active
contentType: Reference
---

# Roadmap entries for version 4, stage 4, top and release

Nineteen entries finish the line: the sequencer and the plugin system become headless, the sequence engine gets its failure policy, and the release checks run. At the end of the stage the simulated sequence loads a plugin and runs a stored sequence on Linux, and the 5 groups of release gates in [version-4-strategy](../version-4-strategy.md) hold. Each entry is meant to be one pull request. [00-Roadmap-Index](00-Roadmap-Index.md) has the status of every entry.

## Sequencer

Seven entries cover milestone [h6-sequencer](../headless-core/04-milestones/h6-sequencer.md) and the engine changes from the code health plan.

### V47: NINA.Sequencer.WPF takes the sequencer views

- **Scope**: 65 code files and 40 XAML files, including the 19 template dictionaries, move out, to the assembly that plugin XAML will name from then on (decision HD23); entities expose icon data from the catalog; the factory builds its lists without an application object; collections replace collection views on the factory and 4 controllers
- **Sources**: [headless-sequencer](../headless-core/03-target-design/headless-sequencer.md); [sequencer-inventory](../headless-core/01-current-state/sequencer-inventory.md)
- **Depends on**: V42, V12
- **Size**: XL
- **Done when**: `NINA.Sequencer` compiles without WPF references, and the sequencer views work in the WPF application

### V48: NINA.Sequencer becomes headless

- **Scope**: `net10.0`; prompts with unattended answers in every entity that asks; the preservation of unknown entities from P24 still holds on the headless assembly; `InternalsVisibleTo` added for `NINA.Test.Headless`; the sequence file round trip through a 3.x build in CI; the third part of the simulated sequence, which runs a stored sequence to its end on Linux
- **Sources**: decision HD11 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [h6-sequencer](../headless-core/04-milestones/h6-sequencer.md)
- **Depends on**: V47
- **Size**: L
- **Done when**: the round trip of the corpus passes in both directions, and the stored sequence completes on the Linux job

### V68: Sequencer on the clock

- **Scope**: the engine, conditions, triggers, instructions and date providers take time and waits from the clock; the factory sets it on an entity and a clone copies it; `ICustomDateTime` and `SystemDateTime` are removed
- **Sources**: decision HD35 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [replaceable-clock](../headless-core/03-target-design/replaceable-clock.md)
- **Depends on**: V48, V67
- **Size**: L
- **Done when**: the analyzer rule is an error in `NINA.Sequencer`, tests cover the clock of a cloned entity, and a stored sequence that waits for dusk and dawn runs to its end with an accelerated clock

### V49: Sequence failure policy

- **Scope**: error behavior for triggers with a default per trigger type; a failed condition marks its container as failed (fixing `SequenceContainer.cs:291-294` overwriting `FAILED` with `FINISHED`); a hung instruction after a local `Interrupt()` timeout follows its error behavior while outer sequence cancellation always propagates as cancellation (CD8); watchdog cancel and restart leaves one watchdog (C3-06); the failure count and list on containers and the sequence
- **Sources**: decisions CD8, CD20, CD21 and CD22 in [code-health-decision-log](../code-health/02-decisions/code-health-decision-log.md); [failure-handling-rules](../code-health/03-target-rules/failure-handling-rules.md)
- **Depends on**: V43, V48
- **Size**: L
- **Done when**: tests show each of the 4 behaviors, and a sequence with a stored trigger setting opens in 3.x without loss of the rest of the file

### V50: Save failure setting and the failure summary

- **Scope**: the setting of a sequence for a failed image save with stop, pause and continue; the pause and resume it needs; the summary of failures in the sequencer view and at the end of a run
- **Sources**: decisions CD5 and CD22; [code-health-open-questions](../code-health/05-open-items/code-health-open-questions.md)
- **Depends on**: V49, V30
- **Size**: L
- **Done when**: with an injected save failure the sequence stops, pauses or continues as set, and the summary lists the failure

### V51: Sequence validation and watchdogs on measured numbers

- **Scope**: validation when something changed instead of on a timer and on every attach; one scheduler for condition watchdogs. Each optimization is made only if its benchmark confirms the cost
- **Sources**: [optimization-candidates](../code-health/01-findings/optimization-candidates.md); [async-and-threading-findings](../code-health/01-findings/async-and-threading-findings.md)
- **Depends on**: V48, P12
- **Size**: M
- **Done when**: each candidate has a measurement and a decision recorded

### V52: Obsolete sequencer members after review, and nullable in the sequencer

- **Scope**: each of the 19 obsolete sequencer members is removed or kept for stored files with a stated reason; project-wide `<Nullable>enable</Nullable>` with warnings as errors across `NINA.Sequencer` and new assembly `NINA.Sequencer.WPF` (revised CD3 and CD27); the pinned threading analyzer rules (CD15) become errors in `NINA.Sequencer`
- **Sources**: decisions CD3, CD11, CD15 and CD27; [nullable-reference-types-plan](../code-health/03-target-rules/nullable-reference-types-plan.md)
- **Depends on**: V49, V07
- **Size**: XL
- **Done when**: the exit gates of `H6` hold, the round trip still passes, and `NINA.Sequencer` and `NINA.Sequencer.WPF` build with project-wide nullable warnings as errors and pinned threading diagnostics as errors

## Plugin system

Seven entries cover milestone [h7-plugin-system](../headless-core/04-milestones/h7-plugin-system.md).

### V53a: Headless plugin loader

- **Scope**: `NINA.Plugin` on `net10.0`; no resource merge and no direct NTFS call in the loader; `PluginAssemblyLoadContext` overrides `Load(AssemblyName)` with the 3 cases of [plugin-contract-surface](../headless-core/03-target-design/plugin-contract-surface.md) (HD19) and `LoadUnmanagedDll` (HD30); `PEReader`/`MetadataReader` metadata inspection skips single-assembly Windows-only plugins and core plugins on Linux (revised HD13)
- **Sources**: [headless-plugin-system](../headless-core/03-target-design/headless-plugin-system.md); [plugin-contract-surface](../headless-core/03-target-design/plugin-contract-surface.md)
- **Depends on**: V48, V01
- **Size**: L
- **Done when**: `NINA.Plugin` targets `net10.0`, a test plugin loads on the Linux job, Windows-only core plugins are skipped and logged there, and a test plugin with its own copy of `Newtonsoft.Json` keeps its stored values

### V53b: Headless composition and view contributions

- **Scope**: full headless composition (`NINA.Composition`, working name) above `NINA.Plugin` called by `NINA/Utility/IoCBindings.cs` and the Linux simulated-sequence test (revised decision HD17); the Windows layer collects plugin dictionaries, looks templates up through one resolver and logs key collisions (HD24, HD25); UI assemblies declare their platform with an attribute and load into the context of their logic assembly (revised HD26); the final part of the simulated sequence, which loads a test plugin and runs its instruction
- **Sources**: [headless-plugin-system](../headless-core/03-target-design/headless-plugin-system.md); [plugin-ui-contributions](../headless-core/03-target-design/plugin-ui-contributions.md); decision HD17 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md)
- **Depends on**: V53a
- **Size**: L
- **Done when**: the test plugin's instruction runs on the Linux job via `NINA.Composition`, and the WPF application shows plugin views as before

### V54: Concurrent plugin loading

- **Scope**: plugins load concurrently, synchronizing shared `PluginLoader` collections, replacing index-based `plateSolverProviders.RemoveRange` rollback and defining the order for what must stay sequential
- **Sources**: [headless-plugin-system](../headless-core/03-target-design/headless-plugin-system.md); [settings-store](../headless-core/03-target-design/settings-store.md)
- **Depends on**: V53b, V04
- **Size**: M
- **Done when**: the load time with the test plugin set is lower than the sequential baseline, and repeated starts produce the same set of loaded plugins

### V64: Supported contract surface for plugins

- **Scope**: every public type of the plugin packages is supported, marked as unsupported or internal, starting from the types that published plugins reference; each interface states whether plugins call or implement it; the analyzer warning for unsupported types; the stored binary test plugin in CI.
- **Sources**: [plugin-contract-surface](../headless-core/03-target-design/plugin-contract-surface.md); decisions HD18 and HD32 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md)
- **Depends on**: V53b, P06, P22
- **Size**: L
- **Done when**: the API baseline has the group and the side of every public type, and the stored test plugin loads and runs without a rebuild

### V55: Plugin packages, API baseline and template

- **Scope**: the headless entry package and the WPF entry package; the public API baseline per package as the reference for later changes; the plugin template with the two-assembly shape, the platform attribute on its UI assembly and nullable on
- **Sources**: decisions HD13 and HD18; [what-changes-for-plugin-authors](../headless-core/03-target-design/what-changes-for-plugin-authors.md)
- **Depends on**: V64
- **Size**: M
- **Done when**: a plugin created from the template builds against the packages and loads

### V56: Nullable reference types in the plugin system and the application

- **Scope**: project-wide `<Nullable>enable</Nullable>` with warnings as errors in `NINA.Plugin` and `NINA.Composition`; the pinned threading analyzer rules (CD15) become errors in both. Legacy Windows-only view and shell projects (`NINA`, `NINA.WPF.Base`, `NINA.CustomControlLibrary`) stay deferred past 4.0 and reported (revised CD3 and CD27)
- **Sources**: decisions CD3, CD15 and CD27
- **Depends on**: V53b, V07
- **Size**: M
- **Done when**: every new assembly and every headless package builds with project-wide nullable warnings as errors and pinned threading diagnostics as errors, and deferred Windows shell and view projects are reported

### V57: Guide for plugin authors

- **Scope**: the complete guide, generated from the API difference against P06 and the ported built-in code: packages, removed and changed members (including `NINADbContext`/`DatabaseInteraction.GetContext()` and `CoreUtil` per HD29 and CD28, and `ICustomDateTime`), settings, exceptions, async device contracts, callbacks on a background thread, the MVVM change (MVVM Light and handwritten commands removed, `BaseINPC` retained, explicit `NotifyCanExecuteChanged` and command error handling), the split dialog seam, and for views the list of view slots, the published XAML resources and the assembly name of each type; the H7 exit report
- **Sources**: [what-changes-for-plugin-authors](../headless-core/03-target-design/what-changes-for-plugin-authors.md); [plugin-compatibility-rules](../image-pipeline/04-target-design/plugin-compatibility-rules.md)
- **Depends on**: V55, P06, P22
- **Size**: M
- **Done when**: every member in the API difference against the 3.x baseline has an entry, and a ported core plugin serves as the worked example

## Release

Five entries cover milestones [h8-release-gate](../headless-core/04-milestones/h8-release-gate.md) and [m8-version-4-release-gates](../image-pipeline/05-milestones/m8-version-4-release-gates.md) and the reported goals of the code health plan.

### V58: Detector settings migration and the NINA v2 validation report

- **Scope**: the migration step that maps a profile on the NINA v1 detector to NINA v2; the report of the validation on real data from A3
- **Sources**: decision D24 in [decision-log](../image-pipeline/03-decisions/decision-log.md); [m8-version-4-release-gates](../image-pipeline/05-milestones/m8-version-4-release-gates.md)
- **Depends on**: V21, V02, P10, A3
- **Size**: M
- **Done when**: corpus profiles with the old detector migrate, and the validation report meets the thresholds from P10

### V59: Simulated night with failures

- **Scope**: the variant of the simulated sequence in which a slew, a filter change and an image save fail, and the remaining failure tests per device operation. The night runs on the accelerated clock
- **Sources**: decisions CD2 and CD27; [failure-handling-rules](../code-health/03-target-rules/failure-handling-rules.md); [replaceable-clock](../headless-core/03-target-design/replaceable-clock.md)
- **Depends on**: V50, V53b, V68
- **Size**: M
- **Done when**: the result of the simulated night reports all 3 failures, which is a release gate, and the count of operations without a failure test is reported

### V60: Final scans and the release report

- **Scope**: the dependency report at 0 inside the boundary; the results of the UI smoke suite on the release commit; the scan for transition code and for Accord metadata; the final pipeline capture; the list of optimization candidates with measurement and decision; the code health numbers
- **Sources**: [h8-release-gate](../headless-core/04-milestones/h8-release-gate.md); [m8-version-4-release-gates](../image-pipeline/05-milestones/m8-version-4-release-gates.md); [code-health-roadmap](../code-health/04-milestones/code-health-roadmap.md)
- **Depends on**: V04, V06, V65, V19, V27, V29, V40, V44, V45, V46, V51, V52, V54, V56, V57, V58, V59, V61, V62, P02, P03, P26, A4, A5
- **Size**: M
- **Done when**: the report shows each of the 5 gate groups in [version-4-strategy](../version-4-strategy.md) as met or names what is missing

### V61: Repository and user documentation for version 4

- **Scope**: `ARCHITECTURE.md` and the architecture documents per project for the version 4 layout; in `NINA.Docs`, the upgrade from 3.x with the way back, the migration and the plugin reinstall
- **Sources**: [h8-release-gate](../headless-core/04-milestones/h8-release-gate.md)
- **Depends on**: V56
- **Size**: M
- **Done when**: every project in the solution has a current architecture document, and the user documentation describes the first start of version 4

### V62: Package publication for the version 4 package set

- **Scope**: the release workflow packs and publishes the new set of packages, the pixel core included, and the installer ships the bundled core plugins for version 4
- **Sources**: [h8-release-gate](../headless-core/04-milestones/h8-release-gate.md); [target-package-layout](../headless-core/03-target-design/target-package-layout.md)
- **Depends on**: V55, A6
- **Size**: M
- **Done when**: a dry run of the workflow produces every package, and a fresh installation from the installer offers every driver
