---
title: Roadmap entries for prework on 3.x
tags:
  - roadmap
  - prework
  - version-3
area: roadmap
status: active
contentType: Reference
---

# Roadmap entries for prework on 3.x

Twenty-seven entries can be done on the 3.x line, before `develop` becomes version 4. None of them breaks a plugin contract or changes stored data. They fall into 3 groups: fixes and removals that are worth having in 3.x for their own sake, guard rails and baselines that later work is measured against, and the move of the vendor drivers into core plugins. Each entry is meant to be one pull request. [00-Roadmap-Index](00-Roadmap-Index.md) has the status of every entry, and [roadmap-entry-conventions](roadmap-entry-conventions.md) explains the fields.

## Fixes and removals

Four entries change behavior or remove code in 3.x. P24 has to be in the 3.x release that A1 makes, because version 4 nightlies share the sequence files with it.

### P01: Remove unused code and the x86 save bridge

- **Scope**: delete `StarDataImport`, `NINA.Sequencer/Logic/ValConverter.cs`, the backup project file of the Accord fork, `ImageSaveMediatorX86` and the x86 branch of the native loader
- **Sources**: decision CD13 in [code-health-decision-log](../code-health/02-decisions/code-health-decision-log.md); [m0-safety-net-and-baselines](../image-pipeline/05-milestones/m0-safety-net-and-baselines.md)
- **Depends on**: none
- **Size**: M
- **Done when**: the solution builds and the test suite passes without the 5 items, and no project or script references them

### P02: Read operation results in slew, focuser, filter and flip instructions

- **Scope**: the instructions for slew to coordinates, focuser moves and filter change, and the meridian flip trigger, fail when the operation reports failure; includes fixing `MeridianFlipVM` (`await Steps.Process()` return value and cancellation path) and checking requested filter equality on `FilterWheelVM` timeouts; no interface changes
- **Sources**: decision CD9; [failure-handling-findings](../code-health/01-findings/failure-handling-findings.md)
- **Depends on**: none
- **Size**: M
- **Done when**: a test per instruction shows status `FAILED` and the error behavior for a failed operation, and the release notes name the 4 changes

### P03: Log unobserved task failures and fix async defects that change no interface

- **Scope**: a handler that logs unobserved task exceptions; the start and stop defects of `DeviceUpdateTimer`; the missing `await` in the Oasis filter wheel; the unbounded wait in `TargetController.Weight`; the watchdog cancel race
- **Sources**: [async-and-threading-findings](../code-health/01-findings/async-and-threading-findings.md); workstream `C1` in [code-health-roadmap](../code-health/04-milestones/code-health-roadmap.md). The handler is planned; the 4 defect fixes on 3.x are proposed here and not decided
- **Depends on**: none
- **Size**: M
- **Done when**: tests show that start, stop and restart of the poller leave at most one loop, and an exception in a discarded task appears in the log

### P24: Unknown sequence entities keep their content

- **Scope**: the 4 placeholder types keep the stored JSON of an entity that is not known or fails to load, and the writer renumbers its object references; a value of a known entity that was first stored inside an unknown one is restored; a trigger or condition that fails to load stays a trigger or condition (`NINA.Sequencer/Serialization/JsonCreationConverter.cs:265`)
- **Sources**: decisions HD11 and HD12 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [unknown-entity-preservation](../headless-core/03-target-design/unknown-entity-preservation.md)
- **Depends on**: none
- **Size**: L
- **Done when**: the 6 test cases of [unknown-entity-preservation](../headless-core/03-target-design/unknown-entity-preservation.md) pass on the real converters, and a sequence with plugin entities keeps all of its values after a load and save without the plugin

## Guard rails and baselines

Twelve entries add tools, data and measurements. They change no product behavior.

### P04: Failure and timeout injection in the simulator devices

- **Scope**: each simulated device can be told to fail or to time out on its next operation, from a test
- **Sources**: workstream `C1`; [failure-handling-rules](../code-health/03-target-rules/failure-handling-rules.md)
- **Depends on**: none
- **Size**: M
- **Done when**: a test makes a simulated slew, filter change and exposure fail on request

### P05: Dependency and code health reports in CI

- **Scope**: the script that counts Windows dependencies per project; the script for the code health numbers; the threading analyzers and nullable warnings in report mode; a CI step that publishes all 3
- **Sources**: [h0-guardrails-fixtures-and-spikes](../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md); [code-health-survey-method](../code-health/01-findings/code-health-survey-method.md); decision CD15
- **Depends on**: none
- **Size**: M
- **Done when**: CI publishes the reports and their numbers match the tables in the plans, or the tables are corrected

### P06: Public API baseline, difference tool and removal list

- **Scope**: the public surface of the 13 packaged projects as generated text files; the tool that compares 2 baselines; the list of image contract members that version 4 removes; the XAML surface as a second baseline: resource keys, view slots and controls with their assembly (decision HD22)
- **Sources**: [h0-guardrails-fixtures-and-spikes](../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md); [m0-safety-net-and-baselines](../image-pipeline/05-milestones/m0-safety-net-and-baselines.md); [plugin-ui-contributions](../headless-core/03-target-design/plugin-ui-contributions.md)
- **Depends on**: none
- **Size**: M
- **Done when**: the baseline exists for all 13 projects, a deliberate member removal shows up in the difference, and a renamed resource key shows up in the XAML baseline

### P07: Migration corpus from real 3.x installations

- **Scope**: profiles, dock layouts, settings files, databases, sequences, templates and targets with personal values removed, plus the tool that removes them
- **Sources**: [h0-guardrails-fixtures-and-spikes](../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md); [user-data-migration](../headless-core/03-target-design/user-data-migration.md)
- **Depends on**: none
- **Size**: M
- **Done when**: the corpus has files from at least 3 installations, one with a long upgrade history and one with plugin content, and 3.x loads every file in a test

### P08: Linux and threading spikes with recorded answers

- **Scope**: one small test program per open question: `Microsoft.Data.Sqlite` running the 15 migration scripts and catalog queries (decision HD29), MEF, Alpaca packages, serial ports and native loading with `External/<rid>/<folder>` (decision HD30) on Linux; the `user.config` selection rule; lossless icon conversion; the thread that COM drivers need
- **Sources**: [h0-guardrails-fixtures-and-spikes](../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md); [headless-open-questions](../headless-core/05-open-items/headless-open-questions.md); [code-health-open-questions](../code-health/05-open-items/code-health-open-questions.md)
- **Depends on**: none
- **Size**: M
- **Done when**: every spike has an answer recorded in the open questions of its plan

### P09: SOFA and NOVAS native builds for Linux

- **Scope**: architecture-parameterized build scripts ready for `arm64` (decision HD30) and `linux-x64` binaries for CI
- **Sources**: [h0-guardrails-fixtures-and-spikes](../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md)
- **Depends on**: none
- **Size**: M
- **Done when**: the reference tests in `NINA.Test/AstrometryTest` pass on Linux against the existing expected values

### P10: Image pipeline reference data and gate thresholds

- **Scope**: stored reference values for output that must stay equal, such as file hashes and statistics, with the tests that compare against them and the thresholds for the performance gates
- **Sources**: [m0-safety-net-and-baselines](../image-pipeline/05-milestones/m0-safety-net-and-baselines.md)
- **Depends on**: none
- **Size**: M
- **Done when**: the tests pass on 3.x and fail when a reference value is changed on purpose

### P11: Image pipeline benchmarks and a repeatable capture

- **Scope**: the comparison data and benchmarks for detection, stretch and debayer; the pipeline capture as a documented, repeatable procedure with invariant-culture CSV formatting in `capture.ps1`; the M0 exit report
- **Sources**: [m0-safety-net-and-baselines](../image-pipeline/05-milestones/m0-safety-net-and-baselines.md)
- **Depends on**: P01, P06, P10
- **Size**: M
- **Done when**: a second capture on the same machine reproduces the baseline numbers within the stated tolerance

### P12: Benchmarks for the optimization candidates

- **Scope**: one benchmark per structural candidate: device polling, sequence validation, logging, catalog search, plus the startup measurement with 200 saved targets
- **Sources**: [optimization-candidates](../code-health/01-findings/optimization-candidates.md); decision CD27
- **Depends on**: none
- **Size**: M
- **Done when**: each candidate has a baseline number on 3.x code

### P22: Repeatable usage scan of published plugins

- **Scope**: the scan tool from [published-plugin-usage-scan](../plugin-usage-scan/published-plugin-usage-scan.md) as a tool of the repository; it takes the latest package of each plugin in the public manifest repository `nina.plugin.manifests`, checks the SHA256 checksum and reads type and member references without loading an assembly. New in this entry: the join with the API difference from P06, so that each changed or removed member has its count of plugins, and a rerun that states what changed since the last run
- **Sources**: [published-plugin-usage-scan](../plugin-usage-scan/published-plugin-usage-scan.md), which holds the first run of 2026-12-20; [what-changes-for-plugin-authors](../headless-core/03-target-design/what-changes-for-plugin-authors.md)
- **Depends on**: P06
- **Size**: M
- **Done when**: a rerun reproduces the numbers of the first run for the same manifest commit, and the report lists the plugins per member of the API difference

### P23: UI smoke suite on the running application

- **Scope**: a UI test project that starts the built application with FlaUI and drives it through UI Automation; a start option that puts the user data of a test run into its own folder; automation identifiers on the controls the flows use; the first 6 flows with the built-in simulators; a step on the Windows job in CI. The suite starts on 3.3, and later milestones add their flows to it
- **Sources**: [ui-smoke-tests](../headless-core/03-target-design/ui-smoke-tests.md)
- **Depends on**: none
- **Size**: L
- **Done when**: the 6 flows pass in CI on 3 consecutive runs, a flow broken on purpose fails with its screenshot and log attached, and a local run leaves the profiles of the user unchanged

### P26: Exit report of the guard rails

- **Scope**: every exit gate of `H0` is checked on the merged line and recorded, together with the removal list, the corpus, the spikes and the usage scan it depends on
- **Sources**: [h0-guardrails-fixtures-and-spikes](../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md)
- **Depends on**: P04, P05, P06, P07, P08, P09, P12, P22, P23, P24
- **Size**: M
- **Done when**: each exit gate of `H0` has its measured value or test name in the milestone note

## Vendor drivers become core plugins

Eleven entries move the Windows driver families out of `NINA.Equipment`. For P15 to P20, one tester checks connect, expose and disconnect with the build of the pull request before the merge. The wider pass A2 runs on the nightly afterwards and gates P21. The batches are proposed; which families share a plugin is an open detail in [headless-open-questions](../headless-core/05-open-items/headless-open-questions.md).

### P13: Loader support for core plugins

- **Scope**: a bundled plugin folder in the installation directory, the rule that the higher version loads, a disabled state for core plugins, and no uninstall for them in the plugin manager
- **Sources**: decisions HD16 and HD21 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [core-driver-plugins-in-3x](../headless-core/04-milestones/core-driver-plugins-in-3x.md)
- **Depends on**: none
- **Size**: L
- **Done when**: a test plugin loads from the bundled folder, a higher version in the user folder replaces it, removing that update restores it, and a disabled core plugin stays disabled across a restart

### P27: Core plugin updates from the NINA repository

- **Scope**: the plugin manager offers and installs a version of a core plugin only from the NINA plugin repository and only with a SHA256 checksum, in the update list, in "update all" and in the version history; a refused update leaves the installed version in use and shows the reason
- **Sources**: decision HD36 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [equipment-driver-packaging](../headless-core/03-target-design/equipment-driver-packaging.md)
- **Depends on**: P13
- **Size**: M
- **Done when**: a test repository that offers a higher version of a core plugin is ignored, a wrong or missing SHA256 checksum stops the installation, and other plugins install as before

### P14: Equipment providers for every driver family

- **Scope**: each remaining vendor and ASCOM COM gets `IEquipmentProvider` classes inside `NINA.Equipment`; the device choosers stop naming vendors
- **Sources**: [core-driver-plugins-in-3x](../headless-core/04-milestones/core-driver-plugins-in-3x.md); [equipment-driver-packaging](../headless-core/03-target-design/equipment-driver-packaging.md)
- **Depends on**: none
- **Size**: L
- **Done when**: the choosers list the same devices as before on the test machines, and no chooser references a vendor type

### P25: Separate the ASCOM device classes from COM

- **Scope**: the 10 ASCOM device classes get their connection from a factory instead of choosing between COM and Alpaca in `GetInstance()`; the Alpaca factories and the shared classes stay in `NINA.Equipment`; the COM factories, the driver list and the setup dialog call are in one folder that P20 moves
- **Sources**: [equipment-driver-packaging](../headless-core/03-target-design/equipment-driver-packaging.md)
- **Depends on**: none
- **Size**: M
- **Done when**: no file outside that folder names a type of `ASCOM.Com`, and an ASCOM COM device and an Alpaca device of each kind connect on a test machine or simulator

### P15: First core plugin as the pilot

- **Scope**: one family that already has a provider moves into its own plugin project, with its native binaries, the build step, the installer change and the license entries; its device views move with it and register under the device view slots, which sets the pattern for P16 to P21 (decision HD28)
- **Sources**: [core-driver-plugins-in-3x](../headless-core/04-milestones/core-driver-plugins-in-3x.md)
- **Depends on**: P13, P14
- **Size**: L
- **Done when**: a fresh installation without network access offers the family's devices, and a tester confirms connect, expose and disconnect

### P16: Core plugins for the vendor SDK families, batch 1

- **Scope**: ZWO, QHY, Atik and FLI, each with its cameras, filter wheels and focusers
- **Sources**: [core-driver-plugins-in-3x](../headless-core/04-milestones/core-driver-plugins-in-3x.md); [equipment-and-solver-inventory](../headless-core/01-current-state/equipment-and-solver-inventory.md)
- **Depends on**: P15
- **Size**: L
- **Done when**: the device list is unchanged and the hardware pass for each family is recorded

### P17: Core plugins for the vendor SDK families, batch 2

- **Scope**: SBIG, Moravian, PlayerOne, ASTPAN and Oasis
- **Sources**: [core-driver-plugins-in-3x](../headless-core/04-milestones/core-driver-plugins-in-3x.md); [equipment-and-solver-inventory](../headless-core/01-current-state/equipment-and-solver-inventory.md)
- **Depends on**: P15
- **Size**: L
- **Done when**: the device list is unchanged and the hardware pass for each family is recorded

### P18: Core plugin for the ToupTek-alike family

- **Scope**: the 7 brands behind the shared wrapper move into one plugin; the files move as they are
- **Sources**: [core-driver-plugins-in-3x](../headless-core/04-milestones/core-driver-plugins-in-3x.md); [legacy-and-outdated-code-findings](../code-health/01-findings/legacy-and-outdated-code-findings.md)
- **Depends on**: P15
- **Size**: L
- **Done when**: the device list is unchanged and the hardware pass for at least 2 brands is recorded

### P19: Core plugins for Canon and Nikon

- **Scope**: the Canon driver with its SDK and the Nikon driver; `nikoncswrapper` moves into the Nikon plugin
- **Sources**: [core-driver-plugins-in-3x](../headless-core/04-milestones/core-driver-plugins-in-3x.md); [target-package-layout](../headless-core/03-target-design/target-package-layout.md)
- **Depends on**: P15
- **Size**: L
- **Done when**: the device list is unchanged and the hardware pass for both is recorded

### P20: Core plugin for ASCOM COM drivers

- **Scope**: the COM factories, the driver list and the provider for every device kind, as separated in P25; the shared ASCOM device classes and Alpaca stay in `NINA.Equipment`
- **Sources**: decision HD16; [equipment-driver-packaging](../headless-core/03-target-design/equipment-driver-packaging.md)
- **Depends on**: P15, P25
- **Size**: L
- **Done when**: ASCOM COM devices of every kind connect from the plugin on a test machine

### P21: Remaining driver plugins and the closing check

- **Scope**: the FTDI-based MGEN transport, AllPro Spike-a-Flat and MetaGuide; removing `ISbigSdk`/`SbigSdk` from `IoCBindings.cs`; the last vendor views, and removal of the type tests in the 5 device selectors, so that every device view comes from a view slot; the check that no vendor SDK type is referenced by `NINA.Equipment`, `NINA.WPF.Base` or the application; a checked manifest for every core plugin, ready for A6
- **Sources**: [core-driver-plugins-in-3x](../headless-core/04-milestones/core-driver-plugins-in-3x.md)
- **Depends on**: P16, P17, P18, P19, P20, P27, A2
- **Size**: L
- **Done when**: the 7 exit gates in [core-driver-plugins-in-3x](../headless-core/04-milestones/core-driver-plugins-in-3x.md) hold
