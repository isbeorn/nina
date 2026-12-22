---
title: Rules for async code, threads and cancellation in version 4
tags:
  - target-rules
  - async
  - threading
  - code-health
area: target-rules
status: active
contentType: Conceptual
---

# Rules for async code, threads and cancellation in version 4

Version 4 removes the 5 structural causes behind the findings in [async-and-threading-findings](../01-findings/async-and-threading-findings.md): device interfaces become async and take a cancellation token, the device poller reads asynchronously with a time limit, commands and discarded tasks get one place that observes failures, serial access stops blocking and getters stop doing work. Ten rules and a `ConfigureAwait(false)` policy say what code looks like afterwards, and pinned analyzers keep them. The owner accepted the rules on 2026-12-20 and clarified CD10 and CD15 on 2026-12-21: decisions CD23 to CD26 in [code-health-decision-log](../02-decisions/code-health-decision-log.md) set the contracts, CD15 pins the analyzers and CD27 makes them a release gate. Decision HD6 allows the interface changes.

## Why the interfaces change first

Three of the 5 causes are contracts, so patching call sites cannot end the pattern:

- **`ICamera`, `IDevice` and the other device interfaces** declare operations that wait for hardware as `void`. A driver can only block
- **`DeviceUpdateTimer`** takes synchronous callbacks. A poll can only be a blocking call
- **`AsyncCommandBase`** is the base of the commands that view models and plugins create

All three are plugin-facing. Changing them is version 4 work and belongs before 4.0 (decision HD18).

## The rules

Ten rules, each with the finding it removes:

| Rule | Replaces |
| --- | --- |
| An operation that waits for hardware, a file or the network returns a task and takes a `CancellationToken` | `void StartExposure`, `void Disconnect` |
| No code blocks on a task: no `.Result`, `.Wait()` or `GetAwaiter().GetResult()` outside a program's entry point | About 30 blocking waits |
| No `Thread.Sleep` and no busy loop; a wait is `Task.Delay` with a token and an upper limit | 12 sleeps, the loop in `TargetController.cs:277` |
| A blocking vendor call is wrapped once, at the driver's edge, and nowhere above it | `Task.Run` around SDK calls in view models |
| `async void` only for a UI event handler, and that handler catches | 23 handlers |
| A task is awaited, returned or handed to one helper that observes it and logs a failure | About 58 discarded tasks |
| A `CancellationTokenSource` has one owner that cancels and disposes it | 17 files that never dispose one |
| A lock is a private object, never `this`, and no device, UI or plugin call happens while it is held | 33 locks on `this` |
| A getter returns a value; it does not wait, start work or talk to a device | Flat device getters, `Weight`, `Image` |
| A callback to a plugin runs on a background thread and never on the UI thread (CD26) | Unknown today |

## The device poller

[device-model](../../headless-core/03-target-design/device-model.md) joins the poller and the worker into one owner per connection and adds the lane for stop calls.

The poller is the place where most device threads meet, so it gets its own design. A poll cycle in version 4 has 5 properties, and decision CD24 adds the device state "not responding":

- **Async reads**: the read callback returns a task and takes a token
- **A time limit per cycle**: a read that exceeds it is abandoned and counted, and the device is reported as not responding, which is not the same as disconnected
- **A failed read is not a lost connection**: the loop continues, and a policy decides after which number of failures the device counts as lost
- **Start and stop are safe to repeat**: the token source exists before the loop starts, a second start is refused, and stop has a time limit
- **Consumers do not run on the poll loop**: a slow consumer delays its own update and no one else's

How consumers are notified, by a queue per consumer or by posting to the caller's context, is a design question for [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md).

## Vendor SDK calls

A vendor SDK call blocks and cannot be cancelled. The rule is to contain that in one place per driver. Decision CD25 makes it the default for every driver, with exceptions per family:

- **One worker per device**: calls to one device run one after the other on a worker that the driver owns, so 2 threads never enter the SDK for the same device
- **A time limit at the worker**: the caller's task fails with a timeout when the SDK does not return; the worker is marked as stuck and the device as not responding
- **Nothing above the driver knows**: view models and instructions await the driver's task

Whether a vendor SDK tolerates calls from a single dedicated thread is verified per family during the core plugin work in [core-driver-plugins-in-3x](../../headless-core/04-milestones/core-driver-plugins-in-3x.md); a family that does not gets its own design.

## Commands

`AGENTS.md` already asks for the `CommunityToolkit.Mvvm` generators in new code, and decision CD10 (clarified 2026-12-21) makes the toolkit the only MVVM stack of version 4. One command model remains for async work:

- **Generated commands**: `[RelayCommand]` (`AsyncRelayCommand`) on an async method replaces `AsyncCommand<T>` and the handwritten `async void Execute`, with no wrapper shim
- **Explicit command error handling**: async command methods call a shared explicit boundary helper or use an explicit `try` and `catch` at command entry so failures reach the command boundary in [failure-handling-rules](failure-handling-rules.md); do not rely on an ambient interceptor on `AsyncRelayCommand`
- **Explicit `CanExecute` wiring**: every migrated command is audited and wired with `[NotifyCanExecuteChangedFor]` or explicit `NotifyCanExecuteChanged()` calls, with no `CommandManager` refresh seam
- **Headless**: command types that need `CommandManager` leave the headless assemblies, see [ui-seams](../../headless-core/03-target-design/ui-seams.md)

## `ConfigureAwait(false)` in headless libraries

Headless library code never assumes a UI `SynchronizationContext`:

- **Headless libraries**: internal `await` expressions inside headless libraries (`NINA.Core` through `NINA.Plugin` and `NINA.Application`) use `ConfigureAwait(false)` so continuations never require a WPF `SynchronizationContext`
- **UI marshaling**: returning to the UI thread happens explicitly through `IUiDispatcher` in [ui-seams](../../headless-core/03-target-design/ui-seams.md) or in the WPF view layer

## Checks

Analyzers turn the rules into build errors, project by project as each converts; errors in every project inside the headless boundary are a gate for the 4.0 release (decision CD27). Decision CD15 (clarified 2026-12-21) accepts `Microsoft.VisualStudio.Threading.Analyzers` as a build-time dependency that ships nothing and pins the exact error rule list:

| Rule checked | Diagnostic |
| --- | --- |
| Blocking on a task | `VSTHRD002` |
| `async void` | `VSTHRD100` |
| Result of an async call not observed | `VSTHRD110` and compiler warning `CS4014` |
| Blocking call where an async one exists | `VSTHRD103` |
| Token not passed on | `CA2016` |

`VSTHRD200` ("Use Async suffix") is explicitly excluded from the error set so stable NINA contracts (`Run`, `Execute`, `ChangeFilter`, `Dither`, `Load`) are not renamed. `VSTHRD110` is the check that would have caught the missing `await` in `OasisFilterWheel.cs:365`, because the compiler warning applies only inside `async` methods.

Two checks need tests instead of analyzers:

- **Poller**: start, stop and restart in any order leave at most one loop; a read that never returns does not block disconnect
- **Cancellation**: each device operation of the simulators ends within a stated time after its token is cancelled

## Order of work

The rules apply in the milestone that opens each project, see [code-health-roadmap](../04-milestones/code-health-roadmap.md). Two pieces come early because others build on them:

- **The task helper and the global handler** for unobserved exceptions, in [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md)
- **The poller and the device interfaces**, in [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md), before the application layer and the sequencer convert

## What stays open

- **COM apartments**: which thread ASCOM COM drivers need, and whether the worker per device has to be a single-threaded apartment
- **Plugins that assume the UI thread**: which plugins touch their user interface in a callback today and break when callbacks run on a background thread (CD26)
- **Scope of the lock review**: 348 lock statements were counted and not all were read
