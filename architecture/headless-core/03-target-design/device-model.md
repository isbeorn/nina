---
title: How version 4 models a device connection
tags:
  - target-design
  - equipment
  - async
  - contracts
area: target-design
status: active
contentType: Conceptual
---

# How version 4 models a device connection

Decisions CD23 to CD25 in [code-health-decision-log](../../code-health/02-decisions/code-health-decision-log.md) make device operations async, add the state "not responding" and give each device one worker. Taken alone they leave 3 cases open: a poll during a long call, an abort during a long call and a command from an instruction that was given up. This note describes the owner of a connection, its states, the 2 lanes of the worker and the contract shape that follows. Names are proposed. The rule for stop calls is part of decision CD25. Roadmap entries V32a to V33 build the design.

## The problem the design solves

Today a driver is called from the thread that needs it:

- **Abort during a download**: `QHYCamera.WaitUntilExposureIsReady` registers `AbortExposure()` on the caller's token (`NINA.Equipment/Equipment/MyCamera/QHYCamera.cs`). With one serial worker, that abort waits for the download it should stop
- **Poll during a download**: a poll that waits behind a download of 20s exceeds any useful limit and would mark a healthy camera as not responding
- **Hardware writes in setters**: 32 members of the device interfaces in `NINA.Equipment/Interfaces` have a public setter, for example `ICamera.Gain` and `IFilterWheel.Position`. A setter cannot take a token or report a timeout

## One owner per connection

One class owns a connected device, with the working name `DeviceSession`. It holds the driver, the worker, the poller, the state and the last snapshot. Mediators talk to the session and never to the driver.

- **Snapshot**: an immutable record of the values from the last poll with the time they were read. Consumers and view models get the snapshot, so no reader touches the driver
- **One writer**: only the session changes state and snapshot
- **Identity**: every session has the device kind and the device identifier. Contracts and events name both

NINA keeps one active session per device kind in 4.0. Because contracts name the device from the start, a second session of a kind is a later addition and not a break (decision HD33 in [headless-decision-log](../02-decisions/headless-decision-log.md)).

## States

Five states describe a connection:

| State | Meaning | Leaves it by |
| --- | --- | --- |
| Disconnected | No session with a driver | Connect |
| Connecting | The driver is being opened | Success, failure or cancel |
| Connected | The last poll or command succeeded | A failed poll, a stuck call or disconnect |
| NotResponding | A read failed or a call exceeded its limit; polling continues (CD24) | A successful read, the failure limit or disconnect |
| Disconnecting | Teardown runs, with a time limit | Always ends in Disconnected |

Busy is not a state. The snapshot names the running operation, for example a download, so the user interface can show it while the device stays Connected.

A condition reads the snapshot and not the driver, so a single failed read does not make it throw and does not end a loop under decision CD21. A condition whose device stays NotResponding throws after the same time limit as an instruction. The safety conditions treat NotResponding as unsafe at once, as they treat a lost connection today (`NINA.Sequencer/Conditions/SafetyMonitorCondition.cs:94`).

An instruction that starts while a device is NotResponding waits for the state to change, up to its own time limit, and then fails with the reason `Timeout`.

## The worker has 2 lanes

The worker keeps the rule of CD25, one call at a time, and adds a path for calls that end another call:

- **Command lane**: connects, commands and polls run one after the other
- **Stop lane**: abort exposure, halt focuser, abort slew, stop dome and stop rotator. A call in this lane runs while the command lane is busy

A driver family declares per stop operation whether its SDK accepts it during another call. The declaration has 2 values:

| Declaration | Behavior |
| --- | --- |
| Concurrent | The stop call runs at once on its own thread |
| Serial | The stop request is next in the command lane; the caller gets its token cancelled at once, and the result of the running call is thrown away |

Serial is the default for a family until a hardware pass proves the other. Eleven camera classes of `NINA.Equipment` call abort from the token callback today, outside any lock that spans families; the hardware pass records the answer per family. A family without such a test stays Serial (decision CD25).

## Rules for polls

A poll never competes with a command:

- **One pending poll**: a second poll is not queued while one waits
- **Skipped while a command runs**: the snapshot stays, with its age. A skipped poll is not a failed read and does not count toward NotResponding
- **The limit starts with the call**: time spent waiting in the lane does not count
- **Split long operations**: a slew, a focuser move and a dome turn are a start command plus polls of the moving flag. They do not occupy the lane while the hardware moves

Only a call that blocks inside an SDK, such as a download, occupies the lane for long.

## Rules for time limits

One number for all calls does not work, because a download and a temperature read differ by orders of magnitude:

- **Per operation**: the driver states a limit for connect, read, command and download; the session has defaults
- **A stuck call**: when a call exceeds its limit, the caller's task fails with `Timeout`, the state becomes NotResponding and new commands fail at once
- **Disconnect always ends**: it tries the stop lane once, waits for its limit and then leaves the stuck thread behind
- **Reconnect after a stuck call**: a new session is refused until the stuck call returned, because a second thread in the same SDK can crash the process. The message says so. A family can state that its SDK allows it

## Commands from an instruction that was given up

Decision CD8 lets a sequence continue after an instruction that ignores cancellation. Two rules keep that instruction from moving hardware later, which risk CR10 in [code-health-risks](../../code-health/05-open-items/code-health-risks.md) describes:

- **Checked at the start**: the worker drops a queued call whose token is cancelled
- **Linked tokens**: the token an instruction gets is cancelled when the engine gives it up, and every device call takes a token (CD23)

A call that already runs inside the SDK finishes. An instruction that passes no token is the remaining gap; the analyzer rule `CA2016` finds it in NINA's own code.

## The contract shape

The device interfaces follow 4 rules. The sketch shows a focuser:

```csharp
public interface IFocuserDevice : IDeviceDriver {
    FocuserCapabilities Capabilities { get; }
    Task<FocuserReading> Read(CancellationToken token);
    Task Move(int position, CancellationToken token);
    Task Halt(CancellationToken token);
    Task SetTemperatureCompensation(
        bool enabled, CancellationToken token);
}
```

- **Reads come as one value**: a driver returns one record per poll. Drivers with separate calls make them inside `Read`
- **Writes are methods**: each setter that reaches hardware becomes an operation with a token
- **Configuration is a parameter**: a value that only prepares the next exposure, such as binning, subframe, gain, offset and readout mode, is part of the exposure request and not state of the device
- **Capabilities are fixed after connect**: what a device can do is read once and cannot change silently

The synchronous `Action` and `SendCommand` members of `IDevice` become async with the same rules.

## What happens to the 32 settable members

The table is a first cut from reading the names; V32a to V32c settle each one:

| Group | Members | Becomes |
| --- | --- | --- |
| Exposure setup | `BinX`, `BinY`, `EnableSubSample`, `SubSampleX`, `SubSampleY`, `SubSampleWidth`, `SubSampleHeight`, `Offset`, `USBLimit`, `Gain`, `ReadoutMode`, `ReadoutModeForSnapImages`, `ReadoutModeForNormalImages` | Part of the exposure request |
| Hardware commands | `TemperatureSetPoint`, `CoolerOn`, `DewHeaterOn`, `DriverFollowing`, `Position`, `LightOn`, `Brightness`, `TempComp`, `Reverse`, `TargetValue`, `PrimaryMovingRate`, `SecondaryMovingRate`, `TrackingEnabled`, `TrackingMode`, `SiteLatitude`, `SiteLongitude`, `SiteElevation` | Async operation |
| Local configuration | `PortName`, `PixelScale` | Setting of the driver |

## Consumers

A consumer gets snapshots, not calls on the poll loop (CD26):

- **One slot per consumer**: a slow consumer gets the newest snapshot when it is ready and misses the ones between. Snapshots describe state, so nothing is lost
- **State changes are not dropped**: a change of the connection state has its own event with a queue
- **An exception** in a consumer is logged with its type name and reaches no other consumer

## How it is tested

Eight tests with the simulators of P04, none with real hardware:

1. A poll during a download of 60s does not change the state
2. An abort during a download ends the caller's wait at once, with a concurrent and with a serial family
3. A read that never returns leads to NotResponding, and disconnect still ends
4. A reconnect after a stuck call is refused with a message and works after the call returned
5. A queued command of a cancelled instruction does not run
6. A failed read followed by a good one returns to Connected
7. A slow consumer does not delay the next poll
8. Connect, cancel and connect again leaves one session

The hardware pass per family (A4) confirms the stop lane declaration.
