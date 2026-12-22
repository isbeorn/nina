---
title: Where async, threading and cancellation are used wrongly today
tags:
  - findings
  - async
  - threading
  - code-health
area: findings
status: active
contentType: Reference
---

# Where async, threading and cancellation are used wrongly today

The survey found about 30 places that block a thread on a task, 23 `async void` handlers, about 58 tasks that are started and never observed and 12 thread sleeps. Most of them trace back to 5 structural causes: synchronous device interfaces, a poller built on synchronous callbacks, an `async void` command base class, a serial helper that mixes blocking and async and getters that hide work. The consequences are hangs, lost exceptions and device calls that outlive the step that started them. This page lists the counts, the findings on the sequence and device paths and the causes. The rules that replace the patterns are in [async-and-threading-rules](../03-target-rules/async-and-threading-rules.md).

## Counts

A text search over the 10 projects gives these numbers; [code-health-survey-method](code-health-survey-method.md) has the patterns and the scope:

| Pattern | Count | Where it concentrates |
| --- | ---: | --- |
| Blocking on a task (`.Result`, `.Wait()`, `GetAwaiter().GetResult()`) | About 47 matches, about 30 of them real | Flat devices in `NINA.Equipment` (11), `SerialSdk`, view models |
| `async void` | 13 methods and 10 `ProfileChanged` lambdas | Device view models, `TemplateController`, `TargetController` |
| Task started and discarded | About 58 of 147 `_ =` lines | Device view models (10 are `_ = updateTimer.Run()`), `PHD2Guider` |
| `Task.Run` | 226 in 100 files | `NINA`, `NINA.WPF.Base`, `NINA.Equipment` |
| `Thread.Sleep` | 12 | Camera drivers, `TargetController`, `ProfileService` |
| `lock` statements | 348 in 63 files; 33 lock on `this` | `Expression.cs` (14), view models in `NINA` (18) |
| `CancellationTokenSource` created | 128; 38 disposed by `using`; 17 files never dispose one | Camera drivers, plate solving, sequencer controllers |

Two things the search did not find are worth stating. No `lock` encloses an `await`. No handler for unobserved task exceptions exists: `NINA/App.xaml.cs:147-148` registers only the dispatcher and application domain handlers, so an exception in a discarded task is lost without a trace.

## Findings on the sequence path

Six findings affect a running sequence. "Checked" means the lines were read a second time after the survey:

| Location | What the code does | Consequence | Checked |
| --- | --- | --- | --- |
| `NINA.Sequencer/SequenceItem/SequenceItem.cs:259-269` | When an instruction ignores cancellation for 2 minutes, the engine logs it, raises the failure event and moves on; the instruction's task keeps running and nobody observes it | The orphaned instruction can still command a device after the sequence continued | Yes |
| `NINA.Sequencer/TargetController.cs:277-280` | The `Weight` getter sleeps in a loop until `NighttimeData` is set; `DeepSkyObjectContainer.cs:92` sets it in a discarded `Task.Run` | If the calculation throws, the getter never returns; when the UI thread sorts targets, the application freezes | Yes |
| `NINA.Sequencer/Conditions/ConditionWatchdog.cs:44-75` | `Cancel` drops the task without waiting for it; the operation takes no token; the token source is never disposed | A `Start` right after `Cancel` can run 2 watchdogs for one condition | Yes |
| `NINA.Sequencer/SequenceItem/SequenceItem.cs:199-209` | The error behavior calls `root.Interrupt()` and discards the task | A failure inside the interrupt is lost | Yes |
| `NINA.Sequencer/Container/SequenceContainer.cs:281` | Conditions are evaluated while the container lock is held | Edits from the UI wait while conditions run | No |
| `NINA/ViewModel/ImageSaveController.cs:96-147` | A handler of a save event has no timeout | One plugin handler that hangs stalls the save queue | No |

The filter change in `NINA.WPF.Base/ViewModel/Equipment/FilterWheel/FilterWheelVM.cs:208-222` belongs to both subjects: its 5 minute timeout is logged and the method returns the filter that was selected before, without an exception. [failure-handling-findings](failure-handling-findings.md) covers it.

## Findings on the device path

Seven findings affect device control:

| Location | What the code does | Consequence | Checked |
| --- | --- | --- | --- |
| `NINA.Core/Utility/DeviceUpdateTimer.cs:89-93` | `Run` creates its token source inside the started task and disposes the previous one without cancelling it | A second `Run` leaves 2 pollers; a `Stop` before the task started cancels nothing | Yes |
| `NINA.Core/Utility/DeviceUpdateTimer.cs:74-79` | `Stop` waits for the poll task without a timeout | A device read that hangs in `GetValuesFunc` (`:101`) makes disconnect and profile change hang | Yes |
| `NINA.Core/Utility/DeviceUpdateTimer.cs:121-128` | Any exception ends the poll loop and reports the device as disconnected; nothing restarts it | One failed read looks like a lost connection | Yes |
| `NINA.Equipment/Equipment/MyFilterWheel/OasisFilterWheel.cs:365` | `CoreUtil.Wait` is called without `await` inside a loop | The 100 ms pause never happens; the loop spins on the SDK | Yes |
| `NINA.Equipment/Equipment/MyFlatDevice/AlnitakFlatDevice.cs:71` and 10 more getters in 3 flat devices | Property getters block on `SerialSdk.SendCommand` | A serial stall blocks the poll thread, and a read from a binding blocks the UI | No |
| `NINA.Equipment/Equipment/MyCamera/AtikCamera.cs:795-798` | `StartExposure` sleeps in a loop until the camera is idle, without timeout or token | The capturing thread blocks without a way out | No |
| `NINA.Equipment/Equipment/AscomDevice.cs:409-484` | Waits up to 1 minute without a token; sleeps 200 ms on the poll thread per failing property | A failing driver slows every poll | No |

`NINA.WPF.Base/Mediator/DeviceMediator.cs:96-109` calls every consumer synchronously on the poll thread. A slow consumer, such as a sequencer trigger, delays the next poll of that device.

## Findings in the application

Five findings concern the user interface and start:

- **Plugin load discarded**: `NINA/ViewModel/ApplicationDeviceConnectionVM.cs:105-111` starts the plugin load in a discarded task; if it throws, `Initialized` never becomes true and the USB watcher never starts
- **Rescan handlers**: `NINA.WPF.Base/ViewModel/Equipment/FlatDevice/FlatDeviceVM.cs:112` and 10 `ProfileChanged` lambdas are `async void`; an exception reaches the dispatcher handler
- **Image getter**: `NINA.Astrometry/SkyObjectBase.cs:242-247` starts a new task on every read until the image is set
- **Database on the UI thread**: `NINA/ViewModel/SkyAtlasVM.cs:794` and `:802` block on database tasks
- **Wait after cancel**: `NINA/ViewModel/ImageControlVM.cs:521` waits with a token that was cancelled the line before, so it never waits; the image pipeline plan replaces this code

## Structural causes

Five causes produce most of the findings, which is why fixing single places would not end the pattern:

- **Synchronous device interfaces**: `NINA.Equipment/Interfaces/ICamera.cs:88-104` declares `StartExposure`, `StopExposure`, `AbortExposure`, `StartLiveView` and `StopLiveView` as `void`, and `IDevice.Disconnect` is `void` too. A driver that has to wait for hardware can only block or sleep
- **A poller on synchronous callbacks**: `DeviceUpdateTimer` takes a `Func` that returns a dictionary and an `Action` that applies it (`:54-62`). Every device read is a blocking call on a pool thread, without a timeout per call
- **An `async void` command entry point**: `AsyncCommandBase.Execute` (`NINA.Core/Utility/AsyncCommand.cs:31`) is `async void`, while `AsyncCommand<TResult>.ExecuteAsync` wraps execution in `NotifyTaskCompletion<TResult>.WatchTaskAsync`, which catches and logs exceptions. Only synchronous throws before returning a `Task` or custom plugin subclasses escape, and view models repeat the `async void` shape
- **A serial helper that blocks**: `NINA.Core/Utility/SerialCommunication/SerialSdk.cs:38-67` takes a semaphore with `Wait()` inside `Task.Run`, and synchronous device getters block on its result
- **Work hidden in getters**: a property getter cannot be awaited, so `Weight`, `Image` and the flat device properties block or start tasks

A sixth point is a compiler gap, not a design: `CoreUtil.Wait` returns a task, and calling it without `await` compiles without a warning in a method that is not `async`.

## What is not verified

The survey read code and ran nothing. Five points are open:

- **Thread of plugin callbacks**: whether any plugin-facing callback runs on the UI thread
- **COM apartments**: which thread ASCOM COM calls need
- **Remaining sites**: not every one of the 226 `Task.Run` and 348 `lock` sites was read
- **`SkyGuardGuider.cs:1047`**: whether the blocking reads there follow an `await` on the same tasks
- **Runtime effect**: how frequently each finding occurs in a real session
