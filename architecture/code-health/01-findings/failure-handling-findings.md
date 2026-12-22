---
title: Where failures are swallowed on the sequence and device paths
tags:
  - findings
  - failure-handling
  - sequencer
  - code-health
area: findings
status: active
contentType: Reference
---

# Where failures are swallowed on the sequence and device paths

A sequence can continue after a failed slew, focuser move, filter change, dither, meridian flip or image save, and end with the status "finished". The cause is not the empty `catch` blocks: those the survey read in the sequencer are harmless guards. The cause is a chain of 3 habits. Device operations report failure as `false`, `null` or a sentinel number next to a notification. Sequence instructions do not read that result. And an instruction that does fail continues by default. This page describes the engine's failure model, the result of each device operation and the cases with the largest effect. The rules that replace this are in [failure-handling-rules](../03-target-rules/failure-handling-rules.md).

## How the engine treats a failure today

The engine has one wrapper per kind of entity, and each kind behaves differently:

| Entity | On an exception | Location |
| --- | --- | --- |
| Instruction | Logged, retried up to `Attempts`, then the error behavior runs; status `FAILED` | `NINA.Sequencer/SequenceItem/SequenceItem.cs:218-326` |
| Container | Child failures do not propagate; the container ends as `FINISHED` | `SequenceItem.cs:272-273` |
| Trigger | Status `FAILED`, log entry and failure event; no error behavior, and a comment marks the gap | `NINA.Sequencer/Trigger/SequenceTrigger.cs:153-167` |
| Condition | Status `FAILED` and the check returns `false`, which the container reads as "loop complete"; `SequenceContainer.cs:291-294` then overwrites `condition.Status = SequenceEntityStatus.FINISHED` | `NINA.Sequencer/Conditions/SequenceCondition.cs:144-149`, `NINA.Sequencer/Container/SequenceContainer.cs:291-294` |

Four facts about the instruction wrapper decide how much of a failure survives:

- **The default is to continue**: `SequenceItem.cs:95` sets `ContinueOnError`; the other behaviors skip the instruction set, abort or jump to the end instructions (`:193-216`)
- **The next instruction runs regardless**: the strategy takes the next instruction with status `CREATED` and does not look at a failed sibling (`Container/ExecutionStrategy/SequentialStrategy.cs:56-64`)
- **The failure event has one listener**: `RaiseFailureEvent` is called without `await` (`SequenceItem.cs:283`), and the only built-in subscriber reacts to camera download errors (`Trigger/Connect/ReconnectOnDownloadFailure.cs:66`)
- **A hung instruction is abandoned**: after 2 minutes without reaction to a cancellation the engine moves on (`SequenceItem.cs:259-264`)

## What each device operation reports

Fourteen operations were traced from the driver to the instruction. "Ignored" means the instruction completes as successful when the operation failed:

| Operation | A failure is reported as | Reaction of the instruction |
| --- | --- | --- |
| Slew | `false`; the driver error is a notification (`NINA.Equipment/Equipment/MyTelescope/AscomTelescope.cs:580-587`) | Ignored by `SlewScopeToRaDec.cs:80` and `SlewScopeToAltAz.cs:163`; checked by `Center.cs:119-122` |
| Sync | `false` | Checked by `SolveAndSync.cs:104-109` |
| Park | `false` and a notification | `ParkScope.cs:67` throws |
| Capture and download | Exceptions (`ImagingVM.cs:255-274`) | Propagated |
| Filter change | `null` for an unknown filter, a log entry for the 5 minute timeout while returning the previous non-null filter, a silent disconnect (`FilterWheelVM.cs:137-142`, `:205-222`) | Ignored by `SwitchFilter.cs:194`; checking for non-null alone misses a timeout because the previous filter is returned |
| Focuser move | `-1` for a timeout or a missing connection (`FocuserVM.cs:181`, `:236-243`) | Ignored by `MoveFocuserAbsolute.cs:62` and the relative and temperature variants |
| Rotator move | `NaN`; a cancellation is swallowed (`RotatorVM.cs:166-167`) | Ignored by `MoveRotatorMechanical.cs:58` |
| Dome shutter and park | `false` | Checked; `CloseDomeShutter.cs:61-66` reads the state again |
| Guiding start | `false`; exceptions swallowed (`GuiderVM.cs:377-379`) | `StartGuiding.cs:69` throws; restarts after a slew, center or autofocus ignore it |
| Dither | `true` whatever the guider answered (`GuiderVM.cs:418-424`) | Nothing to check |
| Plate solve and center | A success flag (`CenteringSolver.cs:143-171`) | `Center` and `SolveAndSync` throw |
| Autofocus | A notification and a `null` report (`AutoFocusVM.cs:279-283`) | `RunAutofocus.cs:93-94` throws; the meridian flip does not |
| Cooling | `false` and a notification (`CameraVM.cs:152-155`) | `CoolCamera.cs:63-65` throws |
| Image save | An event and a notification, later and on another thread | None |

The mediator interfaces fix this shape: `ITelescopeMediator.SlewToCoordinatesAsync` returns `Task<bool>`, `IFocuserMediator.MoveFocuser` returns `Task<int>`, `IFilterWheelMediator.ChangeFilter` returns `Task<FilterInfo>` and `IRotatorMediator.Move` returns `Task<float>`.

## The cases with the largest effect

Nine cases let a session continue in a state the user did not ask for:

- **Slew**: a failed or timed-out slew returns `false`, the instruction restarts guiding and completes (`SlewScopeToRaDec.cs:79-83`). Exposures are taken at the wrong position
- **Meridian flip**: `MeridianFlipVM.cs:199-222` discards `await Steps.Process()` and returns `true` unconditionally unless a step throws; a cancellation returns `true` as well (`:201-202`). The trigger returns the task without reading the result (`MeridianFlipTrigger.cs:157`). A failed recenter and a failed autofocus inside the flip are notifications
- **Focuser move**: a timeout returns `-1` and the instruction completes. Exposures are out of focus
- **Filter change**: `FilterWheelVM.cs:208-222` logs a 5 minute timeout and returns the previous non-null filter instead of throwing or returning `null`. `SwitchFilter.cs:194` ignores the return value, so exposures run through the wrong filter and are labelled with it
- **Dither**: "not guiding", a guider error and a settle timeout all end as success (`PHD2Guider.cs:310-317`, `:353-359`)
- **Exposure processing**: every exception while preparing, enqueueing or collecting statistics is a log entry (`TakeExposure.cs:189-222`), and the exposure is counted before (`:186`)
- **Image save**: see the next section
- **Loop condition**: an exception in a condition ends the loop as if it were complete (`SequenceCondition.cs:144-149`), and `SequenceContainer.cs:291-294` overwrites `condition.Status` with `SequenceEntityStatus.FINISHED` whenever `RunCheck` returns `false`
- **Guiding restart**: a failed restart after a slew or center is ignored, and when the slew throws, guiding is not restarted at all because no `finally` does it (`Center.cs:171-179`)

## What happens when a save fails

The exposure instruction enqueues the frame and returns (`TakeExposure.cs:218`). The save worker retries 3 times (`NINA/ViewModel/ImageSaveController.cs:103`). On failure it raises `ImageSaveFailed` and shows a notification (`:141-151`); a write timeout is a notification and a log entry (`:153-156`). `NINA/ViewModel/Sequencer/SequenceNavigationVM.cs:171-180` forwards the failure to the running sequence as a failure event with an `ImageSaveFailedException`. No built-in entity subscribes to it for that case.

With a full disk or an invalid path the sequence therefore keeps exposing, ends as finished, and every frame is lost.

## Causes

Six causes are behind the cases:

- **Results instead of exceptions**: every mediator operation in the table returns a value that can mean failure, and nothing forces a caller to read it
- **The ASCOM wrapper**: `GetProperty` and `SetProperty` turn a driver error into the last known value, a default or `false` (`NINA.Equipment/Equipment/AscomDevice.cs:434-559`, `:631`); 1 of about 127 call sites asks for an exception
- **Notification as the channel**: 302 calls to `Notification.ShowError`, `ShowWarning` and `ShowExternalError` are in the libraries, a large share next to a `return false`. A notification reaches a person in front of the screen and nothing else
- **Timeout as success**: focuser, filter wheel, guider settle and the 2 minute abandon all continue after the time limit
- **Cancellation swallowed**: rotator, park, the meridian flip and autofocus catch `OperationCanceledException` and return a value
- **No policy outside instructions**: triggers and conditions have no error behavior, and the failure event has no general listener

## What already works

Six mechanisms are right and are the base for the rules:

- **Typed sequence exceptions**: `SequenceEntityFailedException`, the validation variant and `SequenceItemSkippedException` in `NINA.Core/Model`
- **Error behavior and attempts** per instruction (`SequenceItem.cs:193-216`)
- **The failure event** on the root container (`SequenceRootContainer.cs:176-184`), and `ImageSaveFailedException` with a failure stage and a disk-full flag
- **A safety monitor that fails safe**: an error reads as unsafe (`AscomSafetyMonitor.cs:28`), and the unsafe trigger interrupts running instructions
- **Instructions that verify the state**: cover, dome shutter and cooling read the device again and throw (`CloseCover.cs:61-66`, `CloseDomeShutter.cs:61-66`, `CoolCamera.cs:63-65`)
- **Typed camera exceptions** with a reconnect path (`ImagingVM.cs:255-274`)

## What was read and what was not

The survey read the engine, about 25 instructions and the view models for telescope, focuser, filter wheel, rotator, guider, dome, flat device, autofocus and meridian flip. The lines cited for slew, filter change, focuser move, dither, meridian flip, exposure processing, condition and image save were read a second time.

Not read: about 80 empty `catch` blocks in vendor drivers, about 60 in the application, the parallel and conditional execution strategies, and `NINA.Image`, `NINA.Profile` and `NINA.Plugin`. A text search finds 217 empty `catch` blocks in 99 files; those read in the sequencer guard a `Cancel` call. Plugin instructions were not examined.
