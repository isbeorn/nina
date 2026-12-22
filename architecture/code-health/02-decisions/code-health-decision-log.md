---
title: Decisions for the code health plan
tags:
  - decisions
  - adr
  - code-health
area: decisions
status: active
contentType: Reference
---

# Decisions for the code health plan

Twenty-eight decisions are accepted. The project owner took CD1 to CD27 on 2026-12-20, added CD28 on 2026-12-21 and revised or clarified CD3, CD8, CD10, CD15, CD21, CD25 and CD27 on 2026-12-21. CD1 to CD3 add a third plan to version 4: find the code that is outdated or wrong in pattern, fix how failures are handled and turn on nullable reference types. CD4 to CD15 answer the 12 proposals that followed from the survey. CD16 to CD28 settle the 4 rule sets (the failure contract, the sequence engine, the async contracts and the release gates) and the split of `CoreUtil`.

## Accepted decisions

### CD1: version 4 identifies and removes historical and outdated code

Version 4 includes a survey of historical code, technical debt and optimizations that make sense, and plans what to do with each.

- **What the owner asked for**: identify historical outdated code, technical debt areas such as the wrong async handling, and other optimizations that make sense
- **Scope**: every project of the solution; the image pipeline and the Windows dependencies have their own plans and are not surveyed again
- **Consequence**: findings are recorded with evidence in [code-health-survey-method](../01-findings/code-health-survey-method.md) and the findings notes, and each finding gets a place in [code-health-roadmap](../04-milestones/code-health-roadmap.md) or a stated reason to leave it
- **Limit**: the 3 conditions for taking a cleanup in [cleanup-candidates](../../headless-core/03-target-design/cleanup-candidates.md) apply here too

### CD2: an important failure is never swallowed

A failure that matters for an unattended run reaches the sequence and the user. A failure that is not severe may be handled gracefully.

- **What the owner said**: failure handling is especially important for automation in sequences; an important error that is swallowed is not acceptable, and an error that is not severe may be handled gracefully
- **Consequence**: every place that catches a failure decides on purpose whether the failure is severe
- **Consequence**: a notification or a log entry is not a failure channel for code that a sequence depends on
- **Design**: [failure-handling-rules](../03-target-rules/failure-handling-rules.md)

### CD3: nullable reference types are enabled project-wide in new assemblies and headless packages

Project-wide `<Nullable>enable</Nullable>` with warnings as errors is enabled in every new assembly (`NINA.PixelCore`, `NINA.Application`, `NINA.Core.WPF`, `NINA.Core.Windows`, `NINA.Sequencer.WPF`, `NINA.Composition` and core plugins) and every headless package (`NINA.Core`, `NINA.Profile`, `NINA.Astrometry`, `NINA.Image`, `NINA.MGEN`, `NINA.Equipment`, `NINA.PlateSolving`, `NINA.Sequencer` and `NINA.Plugin`), converting legacy internal files too with no `#nullable disable` outside generated code. Only legacy Windows-only view and shell projects (`NINA`, `NINA.WPF.Base`, `NINA.CustomControlLibrary`) are deferred past 4.0 and reported.

- **What the owner asked for**: cut legacy technical debt for a clean modern version 4 slate by enabling project-wide nullable reference types in every new assembly and every headless package
- **Today**: no packaged library enables it; 7 files in `NINA.Sequencer` and `NINA` opt in with a directive
- **History**: narrowed on 2026-12-20 to new assemblies and public contracts; revised on 2026-12-21 to cover every new assembly and every headless package project-wide, deferring only legacy Windows-only view and shell projects past 4.0
- **Design**: [nullable-reference-types-plan](../03-target-rules/nullable-reference-types-plan.md)

## Decisions of the other plans that bind this one

Four decisions from [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md) set the frame:

- **HD6**: version 4 may break interfaces and replaces outdated patterns, which is what makes this plan possible
- **HD11**: sequence, template and target files stay compatible with 3.x, so a cleanup cannot change stored names
- **HD18**: contracts are planned to be stable after 4.0, with a small break in a minor version where a gap is found; a contract-wide change belongs before 4.0
- **HD12**: 3.x receives fixes and small features; a fix for a swallowed failure can go to 3.x where it changes no contract

## Decisions on the proposals from the survey

The owner answered 12 proposals on 2026-12-20. Four answers differ from the recommendation: CD4, CD5, CD8 and CD11.

### CD4: the default error behavior stays "continue"

A new instruction keeps "continue on error" as its default, and the sequence gets no general setting for severe failures. A user sets the behavior per instruction, as today.

- **Differs from the recommendation**: a setting at the sequence root for all severe failures was recommended
- **Consequence**: with the default, a sequence still continues after a failed instruction; what changes in version 4 is that the failure is visible in status, log and failure event
- **Consequence**: showing failures in the result of a container and of the sequence becomes the main way a user learns about them

### CD5: the user chooses per sequence what a failed image save does

A sequence has a setting for a failed image save with 3 choices: stop, pause or continue. The default is stop.

- **Differs from the recommendation**: a fixed "stop and run the end instructions" was recommended
- **Consequence**: the setting is stored with the sequence, which decision HD11 constrains
- **Consequence**: "pause" is new; the engine has no pause that a failure can trigger

### CD6: a failed flip, recenter, settle or dome synchronization fails the meridian flip

The meridian flip trigger fails when the mount flip, the recenter, the settle or the dome synchronization fails. The dome counts when a dome is connected. A failed autofocus inside the flip follows the autofocus setting.

- **Today**: each of them is a notification, and the trigger completes (`MeridianFlipVM.cs:140-148`, `:199`)
- **Open detail**: which setting governs a failed autofocus inside the flip

### CD7: a guider error fails a dither, a settle timeout warns

A dither fails when the guider reports an error or is not guiding. A settle timeout is a warning that the instruction reports, and the instruction completes.

- **Today**: the operation returns `true` whenever `Guider?.Connected == true`, ignoring the return value of `Guider.Dither` (`GuiderVM.cs:418`), and returns `false` when disconnected (`GuiderVM.cs:427`)

### CD8: an instruction that ignores cancellation follows its error behavior

When an instruction does not react to a local `Interrupt()` timeout (for example a condition loop end or trigger) within the time limit, it counts as failed and its own error behavior decides what the sequence does. Outer sequence cancellation (`token.IsCancellationRequested`, such as a user Stop or Abort) always propagates as cancellation.

- **Differs from the recommendation**: stopping the run was recommended
- **Consequence**: with "continue", the sequence goes on while the abandoned instruction may still command a device; [code-health-risks](../05-open-items/code-health-risks.md) lists this as CR10
- **Limit**: the abandoned task is observed and logged, and the time limit per device call in [async-and-threading-rules](../03-target-rules/async-and-threading-rules.md) bounds what it can still do
- **History**: clarified on 2026-12-21 to distinguish outer sequence cancellation from a local `Interrupt()` timeout

### CD9: the result checks for 4 instructions go to 3.x

Slew, focuser move, filter change and the meridian flip result are read by their instructions on the 3.x branch, as fixes.

- **Reason**: no interface changes, and a failure that continues unnoticed is a defect in 3.x as well
- **Scope detail**: the 3.x fix also repairs `MeridianFlipVM.cs:199-222` (which discards `await Steps.Process()` and returns `true` unconditionally) and checks requested filter equality against `FilterWheelVM.cs:208-222` (which returns the previous non-null filter on timeout)
- **Rule that follows**: a failure fix goes to 3.x when it changes no interface; the contract change is version 4 work

### CD10: version 4 has one MVVM stack, keeping BaseINPC as a thin wrapper

Version 4 uses `CommunityToolkit.Mvvm` only. The MVVM Light copy (`GalaSoft`) and NINA's handwritten `RelayCommand` and `AsyncCommand` are removed. `BaseINPC` stays as a thin wrapper deriving from `CommunityToolkit.Mvvm.ComponentModel.ObservableObject`, and `SerializableINPC` stays for the 7 data-contract types with its `[Obsolete]` attribute removed so CD10 does not conflict with CD11 and `C5-03`. Commands use explicit `[NotifyCanExecuteChangedFor]` or `NotifyCanExecuteChanged()` wiring and explicit command error handling, with no wrapper shim and no `CommandManager` refresh seam.

- **Reason**: removing `BaseINPC` would churn 128 internal classes, 2,193 `RaisePropertyChanged` call sites and every plugin view model on the 4.0 critical path with limited gain per file
- **New and reworked code**: uses `CommunityToolkit.Mvvm` source generators as `AGENTS.md` requires
- **History**: revised on 2026-12-20 after initially deciding to remove `BaseINPC`, matching the original recommendation; clarified on 2026-12-21 to remove `[Obsolete]` from `SerializableINPC` and require explicit command notification wiring and error handling without a wrapper shim

### CD11: obsolete members are removed, sequencer members after a review

Every member marked obsolete in 3.x is removed in version 4. The 19 obsolete members in `NINA.Sequencer` are reviewed one by one first, because stored sequence files may need them (decision HD11).

- **Differs from the recommendation**: removing all without a review was recommended

### CD12: the older sequencer stays as it is

The older sequencer (`SimpleSequenceVM` with `CaptureSequenceList`) is a feature of version 4. Its code is converted with the rest and not redesigned.

- **Consequence**: its file format and its migration code stay

### CD13: 3 unused items are deleted

`StarDataImport`, `NINA.Sequencer/Logic/ValConverter.cs` and the backup project file of the Accord fork are deleted. Public types that occur once in the repository wait for the plugin scan.

### CD14: this plan removes the Accord packages

The packages `Accord`, `Accord.Math` and `Accord.Statistics` are removed in workstream `C5`. Each use gets a replacement, and the numerical ones get reference values.

- **Relation**: the image pipeline plan removes the imaging fork; [accord-removal-stages](../../image-pipeline/04-target-design/accord-removal-stages.md) lists the uses of the packages

### CD15: the threading analyzers are a build-time dependency

`Microsoft.VisualStudio.Threading.Analyzers` is added to each project as it converts, and its pinned rule list (`VSTHRD002`, `VSTHRD100`, `VSTHRD110`, `VSTHRD103`, `CS4014` and `CA2016`) becomes build errors inside the headless boundary. `VSTHRD200` ("Use Async suffix") is explicitly excluded so stable NINA contracts (`Run`, `Execute`, `ChangeFilter`, `Dither`, `Load`) are not renamed.

- **History**: clarified on 2026-12-21 to pin the exact error rules and exclude `VSTHRD200`

## Decisions on the rule sets

The owner went through the 4 rule sets on 2026-12-20 and added CD28 on 2026-12-21. Four answers differ from the recommendation: CD18, CD19, CD21 and CD27.

### CD16: a failed operation throws a typed exception

An operation that did not reach the state it was asked for throws an exception with the device, the operation and the reason. A return value holds a result and never means failure.

- **Rejected alternatives**: a result type that an analyzer forces callers to read; keeping `false`, `-1` and `null` and fixing the callers
- **Consequence**: the mediator contracts change their return types, for NINA and for plugins
- **Design**: [failure-handling-rules](../03-target-rules/failure-handling-rules.md)

### CD17: only the handling boundary shows a failure to the user

An operation reports a failure to its caller and shows nothing. The boundary that handles the failure decides what the user sees, so one failure gives one message.

- **Today**: 302 notification calls are in the libraries, a large share next to a `return false`

### CD18: the catch rule is a warning with review

A `catch` for every exception outside the 4 boundaries and an empty `catch` without a comment produce an analyzer warning. Reviewers decide; existing code is cleaned up when it is touched.

- **Differs from the recommendation**: a build error in converted projects was recommended
- **Consequence**: the rule has no hard gate; the count of both forms is reported per milestone

### CD19: reading the state back is required for safety-relevant states only

After a command, an operation reads the device state back and fails on a mismatch where a wrong state risks equipment: roof or shutter, cover and park. Other operations trust the driver's answer.

- **Differs from the recommendation**: reading back wherever the device can report was recommended
- **Consequence**: a driver that reports success for a move that did not happen is not caught for mount position, focuser, filter and rotator

### CD20: a trigger has an error behavior, and its type sets the default

Triggers get the same 4 error behaviors as instructions. Each trigger type sets its own default: the meridian flip defaults to running the end instructions, a trigger such as a dither defaults to continue.

- **Relation**: decision CD6 makes a failed flip fail its trigger; this decides what happens next

### CD21: a failed condition ends the loop and marks the container as failed

When a condition throws, its loop ends, as today, and the container gets the status `FAILED` instead of `FINISHED`.

- **Differs from the recommendation**: keeping the loop running and evaluating again was recommended
- **Today**: `NINA.Sequencer/Container/SequenceContainer.cs:291-294` overwrites `condition.Status = SequenceEntityStatus.FINISHED` whenever `RunCheck` returns `false`, so CD21 changes `SequenceContainer.cs` as well as `SequenceCondition.cs` (clarified on 2026-12-21)
- **Consequence**: one failed evaluation, for example a device read that fails once, ends a loop for the night; the failure is visible

### CD22: containers and the sequence show a failure count and a summary

The status values stay as they are. A container and the sequence get a count and a list of failed entities, shown in the sequencer view and in a summary at the end.

- **Reason**: with the default "continue" (CD4) the result is the main way a user sees failures
- **Rejected alternatives**: a new status value; marking every container with a failed child as failed

### CD23: every device operation that waits for hardware is async

Each device operation that waits for hardware returns a task and takes a cancellation token. Every driver and every device plugin changes its signatures once, before 4.0.

- **Examples today**: `void StartExposure`, `void AbortExposure`, `void Disconnect`

### CD24: a device has a state "not responding"

A read that fails or exceeds its time limit marks the device as not responding, and polling continues. After a set number of failures the device counts as disconnected. Sequences and the user interface can tell the two apart.

### CD25: one worker per device is the default for vendor SDK calls

Every driver runs the calls to one device on one worker with a time limit per call, unless its family is shown to need something else. That is checked per family during the core plugin work.

- **Stop calls**: an abort, halt or stop is queued as the next call of the worker, and the caller stops waiting at once. A family may send it during a running call after a hardware test shows that its SDK accepts that
- **History**: the rule for stop calls was added on 2026-12-21
- **Design**: [device-model](../../headless-core/03-target-design/device-model.md)

### CD26: plugin callbacks run on a background thread

A callback from NINA to a plugin runs on a background thread and never on the UI thread. A plugin that touches its user interface uses the dispatcher seam in [ui-seams](../../headless-core/03-target-design/ui-seams.md).

- **Reason**: the headless core has no UI thread
- **Not verified**: which plugins rely on a UI thread callback today

### CD27: 5 results are release gates, 4 are reported goals

The 4.0 release requires 5 gates: project-wide nullable reference types with warnings as errors in every new assembly and every headless package (CD3), the pinned threading analyzer errors inside the headless boundary (CD15), one MVVM stack with the MVVM Light copy and NINA's own `RelayCommand` and `AsyncCommand` removed (CD10), a measurement with a decision for every optimization candidate and a simulated night in which every injected failure is reported (CD2).

- **Reported, not required (4 goals)**: nullable conversion of legacy Windows-only view and shell projects (`NINA`, `NINA.WPF.Base`, `NINA.CustomControlLibrary`), the failure test per device operation, the removal of obsolete members and the catch rule report
- **Differs from the recommendation**: all 4 goals were proposed as gates
- **History**: revised on 2026-12-20 for CD3 and CD10, and revised on 2026-12-21 to align the gate with project-wide headless nullable reference types (CD3), pinned analyzer rules (CD15) and the reported goals. Later the same day the owner made the simulated night a gate and declined a smaller scope for 4.0: the full cleanup ships in 4.0, so that breaking changes do not continue after it
- **Consequence**: the goal of decision CD2 has one gate, the simulated night; the rest of its progress is visible in the numbers each milestone reports

### CD28: `CoreUtil` is split by responsibility

`NINA.Core/Utility/CoreUtil.cs` is split into focused services without mutable public static fields, coordinated with `IPathService` (`H1` and `H2`) and documented in [what-changes-for-plugin-authors](../../headless-core/03-target-design/what-changes-for-plugin-authors.md).

- **Scope**: 78 published plugins reference `CoreUtil` (`SaveSettings` in 61, `APPLICATIONTEMPPATH` in 19, `Wait` in 16, `Version` in 12; [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md))
- **Consequence**: static utility paths move to `IPathService`, mutable public static fields are removed and remaining responsibilities move to focused services documented in the guide for plugin authors
- **History**: accepted on 2026-12-21

## What is still proposed

The decisions set the rules. Names and shapes in code are proposals until the milestone that builds them:

- **The exception type**: its name and its reasons, in [failure-handling-rules](../03-target-rules/failure-handling-rules.md)
- **The poller**: how consumers are notified, and the number of failures before a device counts as disconnected, in [async-and-threading-rules](../03-target-rules/async-and-threading-rules.md)
- **The order of work**: the table in [code-health-roadmap](../04-milestones/code-health-roadmap.md)

## How to change a decision

Edit this page first, then the notes that cite the decision. A proposal becomes a decision only when the project owner says so.
