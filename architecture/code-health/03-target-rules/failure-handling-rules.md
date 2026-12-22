---
title: How version 4 handles failures
tags:
  - target-rules
  - failure-handling
  - sequencer
  - code-health
area: target-rules
status: active
contentType: Conceptual
---

# How version 4 handles failures

In version 4 an operation that did not reach the state it was asked for throws. A caller that can live without the result catches that on purpose and says so in code. Everything else reaches the sequence engine, which applies one policy to instructions, triggers and conditions. A notification shows a failure to a person; it never replaces the report to the caller. Decision CD2 in [code-health-decision-log](../02-decisions/code-health-decision-log.md) sets the goal: an important failure is never swallowed, and a failure that is not severe may be handled gracefully. The owner accepted the rules on 2026-12-20 (decisions CD4 to CD9 and CD16 to CD22) and clarified CD8 and CD21 on 2026-12-21; each rule names its decision. Type names and shapes in code are proposed. The findings behind the rules are in [failure-handling-findings](../01-findings/failure-handling-findings.md).

## The line between severe and tolerable

The owner's rule needs a test that code can apply. The proposed test looks at what follows, not at what failed:

- **Severe**: the caller asked for a state, and what comes next depends on it. Pointing, focus, filter, rotation, guiding, flip side, a stored frame, a closed roof
- **Tolerable**: the result adds information or comfort, and a defined fallback exists. Statistics for the history, a preview render, a weather reading, a planetarium lookup

The same failure can be either, depending on the caller. A failed autofocus is severe for an instruction that was asked to focus and may be tolerable inside a routine that states "keep the old position". Therefore the operation always reports, and the caller classifies.

## Rules for operations

Five rules apply to every operation a sequence can call (decisions CD16, CD17 and CD19):

- **Failure is an exception**: an operation that does not reach the requested state throws a typed exception. A return value holds a result and never means "it did not work"
- **A timeout is a failure**: an operation that runs out of time throws; it does not return the last known value
- **Cancellation stays cancellation**: when the caller's token is cancelled, `OperationCanceledException` propagates. An internal timeout is converted into a failure, not into a cancellation
- **Verify safety-relevant states**: after a command that changes a roof or shutter, a cover or the park state, the operation reads the state back and throws when it differs. Other operations trust the driver's answer (decision CD19)
- **No notification below the boundary**: an operation does not show a notification for a failure it reports; the boundary that handles the failure decides what a person sees

## The proposed exception shape

One exception type for device operations lets a caller and the engine react to the reason without parsing text. Names are proposed:

```csharp
public enum DeviceFailureReason {
    NotConnected,
    Timeout,
    DriverError,
    Rejected,
    StateMismatch
}

public class DeviceOperationException : Exception {
    public string DeviceKind { get; }
    public string Operation { get; }
    public DeviceFailureReason Reason { get; }
}
```

The existing camera exceptions and `ImageSaveFailedException` stay and fit the same idea. The sequence exceptions in `NINA.Core/Model` remain the engine's own vocabulary.

## Rules for callers

A caller has 3 choices and no fourth:

1. Let the exception pass
2. Catch a specific type, apply a fallback that the code names, and log at warning level with the reason
3. Catch at one of the 4 boundaries below

A `catch` for every exception is allowed only at a boundary. An empty `catch` is allowed only around cleanup that cannot matter, such as cancelling a token source, and has a comment that says so. An analyzer warns about both forms, and review decides (decision CD18).

## The four boundaries

Four places catch everything, and each has a defined reaction:

| Boundary | What it does with a failure |
| --- | --- |
| Sequence engine wrapper | Applies the entity's error behavior, sets the status, raises the failure event |
| Command from the user interface | Reports to the user through the notification seam in [ui-seams](../../headless-core/03-target-design/ui-seams.md) and logs |
| Device poll loop | Marks the reading as failed, applies the reconnect policy; see [async-and-threading-rules](async-and-threading-rules.md) |
| Event fan-out to plugins | Logs with the plugin's name, continues with the next handler |

A fifth, global one is a net and not a boundary: a handler for unobserved task exceptions logs what escaped.

## Rules for the sequence engine

The engine's model is extended, not replaced. Six changes follow from decisions CD5, CD8 and CD20 to CD22:

- **Triggers get an error behavior**: the same 4 choices an instruction has, with a default that the trigger type sets; the meridian flip defaults to running the end instructions (decision CD20)
- **A failed condition marks its container as failed**: the loop ends as today, and the container gets the status `FAILED` instead of `FINISHED` (decision CD21); this also fixes `NINA.Sequencer/Container/SequenceContainer.cs:291-294`, which currently overwrites `condition.Status = SequenceEntityStatus.FINISHED` whenever `RunCheck` returns `false`, as well as `SequenceCondition.cs`
- **Containers and the sequence count failures**: the status values stay; a count and a list of failed entities are shown in the sequencer view and in a summary at the end (decision CD22)
- **The failure event is awaited and has a listener for image saves**: a setting of the sequence decides whether a failed save stops the sequence, pauses it or lets it continue; the default is stop (decision CD5)
- **A hung instruction is a failed instruction**: after a local `Interrupt()` timeout (for example a condition loop end or trigger) exceeds the cancellation time limit, the instruction counts as failed and its error behavior decides (decision CD8); the abandoned task is observed and logged. Outer sequence cancellation (`token.IsCancellationRequested`, such as a user Stop or Abort) always propagates as cancellation
- **Cleanup in `finally`**: an instruction that stops guiding restarts it on every exit path

## Instructions that change behavior

Making operations throw changes what existing sequences do. Three points limit the effect:

- **The default stays "continue"**: decision CD4 keeps it, without a general setting at the sequence root; what changes is that the failure is visible in status, log, attempts and failure event
- **Sequences with stricter behavior react for the first time**: a user who chose "abort on error" for a slew gets the abort that the setting promised
- **Stored files are unchanged**: no stored name changes, so decision HD11 holds

Because the default continues, the result of a container and of the sequence has to show failures; otherwise a user learns about them only from the log.

## What the owner decided for single routines

Three routines have a decided line between severe and tolerable:

| Routine | Fails | Warns | Decision |
| --- | --- | --- | --- |
| Meridian flip | Mount flip, recenter, settle, dome synchronization when a dome is connected | Autofocus inside the flip follows the autofocus setting | CD6 |
| Dither | Guider error, not guiding | Settle timeout | CD7 |
| Image save | What the sequence's setting says: stop, pause or continue | | CD5 |

## What goes to 3.x

Decision CD9 puts 4 fixes on the 3.x branch: the instructions for slew, focuser move and filter change and the meridian flip trigger read the result they ignore today. The 3.x fix also repairs `MeridianFlipVM.cs:199-222` (which discards `await Steps.Process()` and returns `true` unconditionally) and checks requested filter equality against `FilterWheelVM.cs:208-222` (which returns the previous non-null filter on timeout). The rule: a failure fix goes to 3.x when it changes no interface, and the contract change itself, exceptions instead of results, is version 4 work.

## Checks

Four checks keep the rules. The simulated night is a release gate (decision CD27); the other 3 are deliverables of their milestones and are reported:

- **Failure injection in the simulators**: each simulated device can be told to fail or to time out on its next operation
- **One test per operation**: with the injected failure the instruction ends as `FAILED` and the configured error behavior runs
- **A simulated night with failures**: the simulated sequence in [enforcement-and-linux-ci](../../headless-core/03-target-design/enforcement-and-linux-ci.md) has a variant in which a slew, a filter change and a save fail, and the result reports all 3
- **Analyzers**: an empty `catch` without a comment and a `catch` for every exception outside a boundary are warnings, and their count is reported per milestone (decision CD18)

## What this does not cover

Three things are outside these rules:

- **Driver internals**: a vendor SDK that reports success for a move that did not happen is caught only for the safety-relevant states that are read back
- **Plugin instructions**: the rules bind NINA's contracts; a plugin instruction that swallows its own failure is the plugin's
- **Further routines**: autofocus, centering and the flat routines have no decided line yet; each is decided when its code converts
