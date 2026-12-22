---
title: Risks of the code health plan
tags:
  - open-items
  - risks
  - code-health
area: open-items
status: active
contentType: Reference
---

# Risks of the code health plan

Twelve risks follow from the plan. The largest is scope: the work is added to milestones that are already large. The second is behavior: making failures visible changes what existing sequences do. Each risk has its effect, what limits it and what is not covered.

## Risks

### CR1: the headless milestones grow too large

Every milestone gets nullable annotations, async changes, failure rules and removals on top of the headless work.

- **Effect**: milestones take longer, and the line stays open longer while 3.x and version 4 diverge
- **Limit**: keeping `BaseINPC` as a thin wrapper (revised CD10) removes one of the two largest blocks of mechanical churn; the other, project-wide nullable in every headless package, stays a gate (revised CD3 and CD27). The owner confirmed the full scope on 2026-12-21 and accepts the longer line for it
- **Limit**: the 8 numbers per milestone in [code-health-roadmap](../04-milestones/code-health-roadmap.md) show early when a milestone slips; a workstream can lag one milestone for a project without blocking the headless gate
- **Not covered**: contract changes cannot lag past 4.0 without a later break

### CR2: existing sequences behave differently

An instruction that completed after a failed slew now fails.

- **Effect**: a user with "abort on error" gets an abort that never happened before; a user with "continue" sees failed instructions for the first time
- **Limit**: the stored default stays; the release notes name each operation that now reports; the simulated night with failures runs against real sequences
- **Not covered**: a sequence that worked only because a failure was hidden, such as a filter wheel that reports late

### CR3: tolerant handling returns under a new name

A rule that allows "catch and log a warning" can be applied everywhere.

- **Effect**: the code looks compliant and swallows as before
- **Limit**: a tolerated failure names its fallback in code; an analyzer warns about a `catch` for every exception outside a boundary, and review decides (decision CD18); the tests with injected failures show whether an instruction fails
- **Not covered**: plugin code

### CR4: drivers behave differently behind async interfaces

A worker per device and a time limit per call change the timing of vendor SDK calls.

- **Effect**: a driver that worked by accident, on whatever thread called it, fails or hangs
- **Limit**: the change happens per family with the core plugin work, with a hardware pass per family
- **Not covered**: hardware nobody on the project owns

### CR5: nullable annotations are guessed

Marking members nullable until the compiler is quiet records nothing.

- **Effect**: plugin authors get annotations they cannot trust
- **Limit**: public types are annotated from callers and from stored files; the `!` count is reported
- **Not covered**: members whose real behavior only a driver or a plugin knows

### CR6: an optimization is done without a number

A candidate looks obvious and gets changed without a baseline.

- **Effect**: complexity without a measured gain, or a regression nobody sees
- **Limit**: the gate asks for a measurement and a decision per candidate; the benchmarks exist before the change
- **Not covered**: costs that only show on slow hardware

### CR7: a removed type was plugin API

A type that nothing in the repository uses is deleted, and a plugin used it.

- **Effect**: a plugin author finds a gap while porting
- **Limit**: the check against [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md) before deletion; the guide for plugin authors lists every removal; a small break in a minor version can restore a type (decision HD18)
- **Not covered**: plugins that are not public

### CR8: fixes are made twice

A failure fix goes to 3.x as a result check and to version 4 as a contract change.

- **Effect**: double work and 2 behaviors to test
- **Limit**: only fixes that change no interface go to 3.x, and each has its version 4 counterpart recorded, under the rule for 3.x features in decision HD12
- **Not covered**: the time between the two

### CR9: removing MVVM Light and handwritten command classes

Revised decision CD10 keeps `BaseINPC` as a thin wrapper over `ObservableObject` and `SerializableINPC` for the 7 data-contract types, retiring the earlier risk of rewriting 128 base classes and 2,193 `RaisePropertyChanged` call sites.

- **Remaining effect**: the MVVM Light copy (`GalaSoft`) and NINA's own `RelayCommand` and `AsyncCommand` are still removed, which affects callers of those command types in NINA and plugins
- **Limit**: the guide for plugin authors documents the replacement `CommunityToolkit.Mvvm` command types, and the WPF view tests check bindings after command replacement

### CR10: an abandoned instruction keeps commanding a device

Decision CD8 lets the instruction's error behavior decide after the cancellation time limit. With "continue", the next instruction starts while the old one may still run.

- **Effect**: 2 instructions command the same device, for example a slew that is still running under a new exposure
- **Limit**: the abandoned task is observed and logged; the worker per device runs calls one after the other and has a time limit per call; the sequence result shows the instruction as failed
- **Limit**: the worker drops a queued call whose token is cancelled, see [device-model](../../headless-core/03-target-design/device-model.md)
- **Not covered**: plugin instructions that do not use NINA's device contracts or pass no token

### CR11: the failure goal has one release gate

Decision CD27 makes the simulated night with failures a gate. The failure test per operation and the catch rule stay reported goals.

- **Effect**: version 4 can be released with operations that still hide a failure, while the plan's main finding is about exactly that
- **Limit**: the simulated night has to report its 3 injected failures before a release
- **Limit**: the contract change itself is a gate in effect, because an operation that throws cannot be ignored by a caller; the numbers per milestone show the rest
- **Not covered**: routines that catch and continue, which only the failure tests would show

### CR12: plugins that assume the UI thread break

Decision CD26 moves every plugin callback to a background thread.

- **Effect**: a plugin that updates its user interface inside a callback throws or corrupts state, and the failure depends on timing
- **Limit**: the guide for plugin authors states the rule with the dispatcher seam as the replacement; the plugin fixtures in the test project cover the case
- **Not covered**: plugins that are ported without reading the guide; such a defect shows only at run time

## Risks of the other plans that this plan changes

- **HR15 in [headless-risks](../../headless-core/05-open-items/headless-risks.md)**: contract gaps found after 4.0. This plan adds contract changes (async signatures, exceptions, annotations) and so adds to what can be wrong at 4.0
- **R6 in [risks](../../image-pipeline/06-open-items/risks.md)**: new image contracts miss a real use. The failure rules add the case of a save or prepare failure to those contracts
