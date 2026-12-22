---
title: Code health roadmap
tags:
  - roadmap
  - milestones
  - code-health
area: milestones
status: active
contentType: Reference
---

# Code health roadmap

The code health plan has 6 workstreams and no milestones of its own. Each workstream does its work for a project in Stage 1 or in the headless milestone that opens that project, so that a file is changed once for all 3 plans. Two pieces start before the version 4 line opens: fixes on 3.x for instructions that ignore a result plus interface-safe async fixes, and baseline measurements. This page defines the workstreams, shows what each one does per milestone and lists the gates for the 4.0 release. The order is proposed; decisions CD1 to CD28 in [code-health-decision-log](../02-decisions/code-health-decision-log.md) set the goals, the rules and the gates.

## Workstreams

| Workstream | Goal | Design |
| --- | --- | --- |
| `C1` Guard rails | Analyzers, failure injection in the simulators, baselines and benchmarks exist before code changes | This page |
| `C2` Failure handling | No important failure is swallowed (CD2, CD4 to CD9, CD16 to CD22) | [failure-handling-rules](../03-target-rules/failure-handling-rules.md) |
| `C3` Async and threading | The 5 structural causes are gone and the 10 rules hold (CD1, CD15, CD23 to CD26) | [async-and-threading-rules](../03-target-rules/async-and-threading-rules.md) |
| `C4` Nullable reference types | Project-wide `<Nullable>enable</Nullable>` with warnings as errors in every new assembly and every headless package; legacy Windows view and shell projects deferred past 4.0 (CD3, CD27) | [nullable-reference-types-plan](../03-target-rules/nullable-reference-types-plan.md) |
| `C5` Outdated code | Obsolete members, compatibility paths in runtime code, unused code, MVVM Light and handwritten command classes, superseded dependencies and `CoreUtil` static state are removed or split; `BaseINPC` stays as a thin wrapper (CD1, CD10 to CD14, CD28) | [legacy-and-outdated-code-findings](../01-findings/legacy-and-outdated-code-findings.md) |
| `C6` Measured optimizations | Each candidate is measured, then fixed or dismissed with numbers (CD1) | [optimization-candidates](../01-findings/optimization-candidates.md) |

## Why the work is done inside the headless milestones

Three reasons speak against a separate cleanup phase:

- **One pass per file**: the headless plan moves and changes most files of every project; a second pass for nullable annotations or async signatures would touch them again
- **Contracts change once**: device interfaces lose WPF types, become async and get annotations in the same milestone, so plugin authors see one change per contract
- **A cleanup phase at the end gets cut**: work that is part of a milestone's exit gate is done; work that waits for "later" competes with the release

The cost is that each milestone grows. [code-health-risks](../05-open-items/code-health-risks.md) lists that as the first risk.

## What happens in each milestone

| Milestone | `C2` Failures | `C3` Async | `C4` Nullable | `C5` Outdated code | `C6` Optimization |
| --- | --- | --- | --- | --- | --- |
| On 3.x, before the line opens | Instructions read the results they ignore today: slew, focuser move, filter change, flip (CD9, `P02`) | Unobserved task exception handler and 4 interface-safe async defect fixes (`C3-01`, `P03`) | | The 3 unused items (CD13, `P01`); `P14` and `P18` remove vendor creation from choosers and move ToupTek-alike into a core plugin | Baseline measurements of the candidates (`P12`) |
| [h0-guardrails-fixtures-and-spikes](../../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md) | Failure injection in the simulators (`P04`) | Analyzers in report mode, counts recorded (`P05`) | Agreed forms for bindings, imports and serialized types | | Benchmarks for polling, validation, logging, search (`P12`) |
| [h1-user-data-migration-and-settings-store](../../headless-core/04-milestones/h1-user-data-migration-and-settings-store.md) and [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) (Stage 1) | Catch-rule analyzer warnings (`V07` / `C1-05`) | Threading analyzers at warning level and discarded-task helper (`V07` / `C3-02`) | Nullable conventions for bindings, imports and serialized types (`V07` / `C4-01`); `NINA.PixelCore` on from creation (`V08`) | Profile and layout migration steps (`H1`); plugin folder copy removed (`V01`); one MVVM stack without `GalaSoft` or handwritten commands (`V05` / `C5-04`, CD10); remove 84 obsolete members outside sequencer and raw converter choice (`V06` / `C5-03`, `C5-07`, CD11) | |
| [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md) | Exception types; notification as a seam (`V16`) | Pinned analyzer errors in foundation libraries (CD15) | Project-wide NRT in `NINA.Core`, `NINA.Profile`, `NINA.Astrometry` (`V17`) | Replace `Accord.Math` and `Accord.Statistics` in the host before `V25` deletes `Accord.Imaging` (`V18` / `C5-05`, CD14); split `CoreUtil` (`V19`, CD28) | Logger sinks, shared HTTP client (`V19`) |
| [h3-image-library](../../headless-core/04-milestones/h3-image-library.md) | `ImageSaved` per-subscriber fan-out boundary (`M6` / `V30` / `C2-06`) | Pinned analyzer errors in image libraries (CD15) | Project-wide NRT in `NINA.Image`, `NINA.MGEN` (`V37`) | `Accord.Imaging` fork deleted (`V25`, after `V18` / `C5-05`) | |
| [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md) | Device operations throw; ASCOM wrapper reports errors (`V32a` to `V32c`); device event boundary (`C2-06`) | Async device interfaces, poller, worker per device (`V32`, `V33`) | Project-wide NRT in `NINA.Equipment`, `NINA.PlateSolving` (`V40`) | ToupTek-alike SDK deduplication inside its core plugin (moved in `P18`) | Poll and broadcast volume (`V33`) |
| [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md) | Mediators, flip, autofocus, image save policy (`V43`); mediator event boundary (`C2-06`) | Handlers and getters (`V41b`, `V42`) | Project-wide NRT in `NINA.Application` (`V46`); `NINA.WPF.Base` deferred past 4.0 | Dock and tool fallbacks; device chooser deduplication (`C5-08`, after `P14` removes vendor creation in 3.x) | Startup and timers bound to use (`V44`); catalog search and survey cache (`C6-04` / `V45`) |
| [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md) | Error behavior for triggers and conditions, container result, save failure setting (CD5, `V49`, `V50`) | Watchdog, hung instruction (CD8, `V49`) | Project-wide NRT in `NINA.Sequencer`, `NINA.Sequencer.WPF` (`V52`) | Obsolete sequencer members after review (CD11, `V52`) | Validation on timer and on attach (`V51`) |
| [h7-plugin-system](../../headless-core/04-milestones/h7-plugin-system.md) | Remaining plugin event fan-out boundaries (`C2-06`) | Thread documented per callback (CD26) | Project-wide NRT in `NINA.Plugin` (`V56`); `NINA` and `NINA.CustomControlLibrary` deferred past 4.0 | | Concurrent plugin load (`V54`) |
| [h8-release-gate](../../headless-core/04-milestones/h8-release-gate.md) | Simulated night with failures, gate (`V59`, CD27) | Pinned threading analyzers as errors inside headless boundary, gate (CD15, CD27) | Project-wide NRT in all new assemblies and headless packages, gate; legacy Windows view and shell projects reported (CD3, CD27) | MVVM Light and own commands removed, gate; obsolete members reported (CD10, CD27) | Decision per candidate, gate (CD27) |

Solution-wide mechanical work (`V05` = `C5-04`, `V06` = `C5-03` and `C5-07`, `V07` = `C1-05`, `C3-02` and `C4-01`) runs in Stage 1 ([v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md)) before `H2` to `H7` move files between assemblies. The core plugin work on 3.x in [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md) moves the drivers first (`P14` removes vendor creation from choosers and `P18` moves the ToupTek-alike family). Driver-internal findings, such as the sleeping loops in camera drivers, are fixed when a driver family moves into its plugin.

## Guard rails come first

Workstream `C1` is the condition for the others. Five deliverables are done on 3.x in the time of [h0-guardrails-fixtures-and-spikes](../../headless-core/04-milestones/h0-guardrails-fixtures-and-spikes.md), as roadmap entries P03, P04, P05 and P12:

- **Analyzers in report mode**: the threading analyzers and the nullable warnings run on every project and their counts are recorded, without failing the build
- **A count report**: the numbers in [code-health-survey-method](../01-findings/code-health-survey-method.md) are produced by a script, so each milestone can show the change
- **Failure injection**: each simulator can fail or time out on its next operation
- **Benchmarks**: one per structural candidate in [optimization-candidates](../01-findings/optimization-candidates.md), on 3.x code, so that a later number has a baseline
- **A handler for unobserved task exceptions** that logs, as the first change with an effect at run time

## Gates for the 4.0 release

Decision CD27 (revised 2026-12-21) makes 5 results release gates. They are additions to [h8-release-gate](../../headless-core/04-milestones/h8-release-gate.md):

- **Nullable**: every new assembly and every headless package has project-wide `<Nullable>enable</Nullable>` and `<WarningsAsErrors>Nullable</WarningsAsErrors>`, with 0 `#nullable disable` directives outside generated code; deferred legacy Windows-only view and shell projects and `!` operators are reported (CD3)
- **Async**: the pinned threading analyzer rules (`VSTHRD002`, `VSTHRD100`, `VSTHRD110`, `VSTHRD103`, `CS4014` and `CA2016`, excluding `VSTHRD200`) are errors in every project inside the headless boundary, with no suppression that lacks a reason (CD15)
- **One MVVM stack**: the MVVM Light copy (`GalaSoft`) and NINA's own `RelayCommand` and `AsyncCommand` are gone (`BaseINPC` stays as a thin `ObservableObject` wrapper and `SerializableINPC` stays without `[Obsolete]`, CD10)
- **Optimization**: every candidate has a measurement and a decision
- **Simulated night with failures**: a slew, a filter change and a save fail, and the result reports all 3 (CD2)

Four results are goals. Each milestone reports them, and none blocks the release:

- **Legacy nullable conversion**: legacy Windows-only view and shell projects (`NINA`, `NINA.WPF.Base`, `NINA.CustomControlLibrary`)
- **Failure test per device operation**: an injected failure fails the instruction and its error behavior runs
- **Obsolete code**: no `[Obsolete]` member from 3.x remains, apart from sequencer members that the review keeps for stored files (CD11)
- **Catch rule**: the count of empty `catch` blocks without a comment and of `catch` blocks for every exception outside the 4 boundaries (CD18)

The goal of decision CD2 therefore rests on the simulated night as a gate, and on the reported numbers and review for the rest.

## What is reported per milestone

Each milestone's exit report states 8 numbers for the projects it converted, so progress is visible without reading code:

1. Projects with nullable on
2. `!` operators and disabled nullable regions
3. Blocking waits
4. `async void` methods
5. Discarded tasks outside the helper
6. Empty `catch` blocks
7. Notification calls below a boundary
8. `[Obsolete]` members

The pull requests behind the workstreams are tracked as entries on the board in [00-Roadmap-Index](../../roadmap/00-Roadmap-Index.md). The work items of the workstreams are in [c1-work-items](../../work-items/c1/c1-work-items.md), [c2-work-items](../../work-items/c2/c2-work-items.md), [c3-work-items](../../work-items/c3/c3-work-items.md), [c4-work-items](../../work-items/c4/c4-work-items.md), [c5-work-items](../../work-items/c5/c5-work-items.md) and [c6-work-items](../../work-items/c6/c6-work-items.md), each with its completion checks and evidence.

## What is not planned here

- **Splitting large classes for size alone**: a 1,700 line driver is split when its plugin work or its async change needs it, not for the line count
- **A rewrite of the sequence format**: decision HD11 keeps it
- **A redesign of the older sequencer**: it stays as it is (CD12)
- **A new database layer**: decided in the headless plan as `Microsoft.Data.Sqlite` (HD29)
- **Style-only changes**: formatting and naming follow `.editorconfig` when a file is touched
