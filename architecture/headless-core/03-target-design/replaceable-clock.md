---
title: A replaceable clock for time, waits and timers
tags:
  - design
  - testing
  - version-4
area: design
status: active
contentType: Conceptual
---

# A replaceable clock for time, waits and timers

Code that needs the time or waits for it takes both from one injected clock, the type `TimeProvider` of .NET. A test can then set the time, and the simulated night runs hours of a sequence in minutes. The night with injected failures is a release gate (decision CD27 in [code-health-decision-log](../../code-health/02-decisions/code-health-decision-log.md)), so the clock has to be in place before it. Decision HD35 in [headless-decision-log](../02-decisions/headless-decision-log.md) sets the type.

## What the code does today

An interface for the time of day exists and covers a small part of the code. The counts are from 2026-12-22, over tracked C# files outside the test, benchmark and Accord projects:

- **Direct reads**: 280 lines in 97 files read `Now`, `UtcNow` or `Today` of `DateTime` or `DateTimeOffset`: 98 in the sequencer, 68 in equipment, 58 in the 3 foundation projects
- **Direct waits**: 214 lines in 98 files call `Task.Delay`, `Thread.Sleep` or `CoreUtil.Wait` and `CoreUtil.Delay`, or create a timer; 113 of them are in equipment
- **`ICustomDateTime`**: has `Now` and `UtcNow` (`NINA.Core/Utility/CustomDateTime.cs:19`) and says nothing about waits; its users create a `SystemDateTime` themselves, for example `NINA.Sequencer/Conditions/TimeCondition.cs:53`

A clock that only replaces the time of day does not help the simulated night: an instruction that waits until dusk would read the new time and still wait in real time.

## One clock for 3 needs

`TimeProvider` is part of the base class library, so it adds no dependency to a headless package. It covers each need:

| Need | Today | With the clock |
| --- | --- | --- |
| Time of day | `DateTime.Now`, `ICustomDateTime` | `GetLocalNow()`, `GetUtcNow()` |
| Elapsed time | `Stopwatch`, difference of 2 reads | `GetTimestamp()`, `GetElapsedTime()` |
| Waits and timers | `Task.Delay`, `Thread.Sleep`, timers | `Task.Delay` with the clock, `CreateTimer()` |

`ICustomDateTime` and `SystemDateTime` are removed when their last user has changed. The class `NINA.Sequencer.Utility.DateTimeProvider.TimeProvider` has the same short name and stays as it is, because its type name can be stored in sequence files (decision HD11). A file that needs both writes the full name of one.

## How code gets the clock

The clock comes in through 3 ways, and none is a static field:

- **Services and view models**: a constructor parameter; the application registers `TimeProvider.System`
- **Sequence entities**: a property that the sequencer factory sets and that a clone copies, with `TimeProvider.System` as the default. A plugin entity that does not use it works as before, in real time
- **Static helpers**: a parameter; `CoreUtil.Wait` and `CoreUtil.Delay` take the clock in the split of V19 or in V66, whichever merges second

## What stays on real time

Some code must not follow a simulated clock, because it guards against real work that takes real time:

- **Limits for real work**: the time after which a driver call, a web request or a process counts as hanging
- **Driver plugins**: a wait that a vendor SDK needs between 2 calls
- **Log entries and file timestamps of the application itself**: they describe the run and not the simulated night

The time stamps in an image header are not in this list. They come from the clock, so that a simulated night has plausible images.

## Clocks for tests

Tests use one of 2 clocks:

- **Fixed clock**: `FakeTimeProvider` from the package `Microsoft.Extensions.TimeProvider.Testing`, in the test projects only; the test moves the time
- **Accelerated clock**: a small class in the test project that runs a stated factor faster than real time, waits and timers included. At the proposed factor of 60, a night of 10 hours takes 10 minutes. The simulated night uses this one, because nothing has to detect when the sequence is idle

## How it is enforced

A project that has changed to the clock refuses a direct read or wait. The analyzer rule for banned members reports `DateTime.Now`, `DateTime.UtcNow`, `DateTime.Today`, `Thread.Sleep` and `Task.Delay` without a clock as an error there. An exception for real time has its reason next to it, as [work-item-conventions](../../work-items/work-item-conventions.md) asks for every suppression.

## Order of the work

Three entries change the code layer by layer, after each layer has become headless:

1. **V66**: the rule, the analyzer and the 3 foundation projects. The device contracts in V32a start after it, so that new code uses the clock from the start
2. **V67**: devices, solvers and the application layer, with the simulators
3. **V68**: the sequencer, after which V59 can run the night
