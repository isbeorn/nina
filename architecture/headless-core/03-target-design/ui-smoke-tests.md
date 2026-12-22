---
title: UI smoke tests on the running application
tags:
  - target-design
  - testing
  - wpf
area: target-design
status: active
contentType: Conceptual
---

# UI smoke tests on the running application

A small suite starts the built NINA application and drives it through its user interface, with the simulators as devices. It replaces the manual checks of the WPF application that the milestones would otherwise need, and it starts as prework on 3.3, so that the same flows run on 3.x and on version 4. The suite uses FlaUI. The owner asked for the suite and for its start on 3.3 on 2026-12-20; the details on this page are proposed.

## Why the suite starts on 3.3

The plan moves types, resources and view models between assemblies in every milestone from `H2` on. Risk HR8 in [headless-risks](../05-open-items/headless-risks.md) is that the WPF application regresses while that happens.

- **A reference before the change**: a flow that passes on 3.3 states how the application behaves today. The same flow on version 4 is the parity check
- **Less manual work**: 7 checks in the work items ask for a recorded manual check of the WPF application; 6 of them can use a flow
- **Value on 3.x**: the suite guards the nightly builds of 3.3 from its first flow

## What FlaUI is

FlaUI is a .NET library for UI tests of Windows applications. It wraps Microsoft UI Automation, the interface that screen readers use.

- **Packages**: `FlaUI.Core` and `FlaUI.UIA3`, version 5.0.0 of 2025-02-25
- **Target**: the packages target `net8.0-windows`, which a `net10.0-windows` test project can reference
- **License**: MIT
- **License files**: the packages are test dependencies and are not shipped. `NINA/3rd-party-licenses.txt` lists none of the test packages in use today, so FlaUI gets no entry by the same practice

## The test project

The suite is a test project of its own, with the working name `NINA.Test.UI`. The unit tests in `NINA.Test` stay as they are.

- **Why separate**: a flow starts a process, needs a desktop session and takes seconds. A run of the unit tests does not start one
- **Launcher**: one helper starts the built executable with its start options, waits for the main window and closes the application at the end
- **On failure**: the helper stores a screenshot, the log file of the application and the tree of UI elements with the test result

A flow reads like this sketch:

```csharp
[Test]
public void Snapshot_shows_an_image() {
    using var app = NinaApp.Start(profile: "smoke");
    app.Tab("Tab.Equipment").Select();
    app.Button("Camera.Connect").Invoke();
    app.WaitUntil(() => app.Text("Camera.Status").Is("Connected"));

    app.Tab("Tab.Imaging").Select();
    app.Button("Imaging.Snapshot").Invoke();

    app.WaitUntil(() => app.Element("Image.Panel").HasImage());
    app.Log.Should().NotContainErrors();
}
```

`NinaApp` is the launcher of the suite, a thin layer over FlaUI. The identifiers are examples.

## User data of a test run

The application has no way to keep the data of a test run apart from the data of the user. That has to change before the first flow.

- **Today**: the data root is the static field `CoreUtil.APPLICATIONTEMPPATH` (`NINA.Core/Utility/CoreUtil.cs:33`), which 49 places read. The profile folder is below it (`NINA.Profile/ProfileService.cs:33`). No start option and no environment variable changes it
- **Proposed**: a start option that sets the data root before anything reads it, next to the existing options in `NINA/Utility/CommandLineOptions.cs`
- **A prepared profile**: the suite copies a profile with the simulators selected and an image folder in a temporary directory into the data root of the run
- **Limit on 3.x**: `user.config` of `Properties.Settings` is located by .NET and not by the data root. A local run shares it with the installed application until the settings store replaces it (decision HD9)

The existing start options help: `--profileid` selects the prepared profile, `--sequencefile` with `--runsequence` and `--exitaftersequence` runs a sequence without a click, and `--disable-hardware-acceleration` suits a CI runner.

## How a flow finds a control

A flow finds a control by its automation identifier and never by its text, because the user interface is localized.

- **Today**: 1 XAML file sets `AutomationProperties.AutomationId`
- **Fallback**: WPF reports the `x:Name` of an element as its automation identifier when none is set. This is expected and is confirmed with the first flow
- **Rule**: an identifier is added for each control that a flow uses, in the form `Area.Control`. A flow does not rely on the position of a control in the tree
- **Contract for tests**: a renamed identifier breaks a flow, so identifiers change together with the flows

## The first flows

Six flows make the first version. They use the devices that NINA brings itself: the simulator camera, the simulator safety monitor and the simulator flat device.

| Flow | What it proves |
| --- | --- |
| Start and close | The main window appears, every main tab opens, and the application closes with exit code 0 and no error in its log |
| Connect and disconnect | The simulator camera connects, shows its state and disconnects |
| Snapshot | An exposure of the simulator camera shows an image and its statistics in the image panel |
| Options | A changed value is still there after a restart |
| Sequence | A stored sequence with exposures runs to its end and saves its files |
| Plugins page | The page opens and lists the installed plugins without an error |

NINA has no built-in simulator for a mount, a focuser or a filter wheel. Flows that need one wait for the answer of the spike on the Alpaca simulators in [h0-guardrails-fixtures-and-spikes](../04-milestones/h0-guardrails-fixtures-and-spikes.md).

## Rules against unstable flows

A flow that fails now and then costs more than a manual check. Five rules keep the suite small and stable.

- **Wait for a condition**: a flow waits until a state is reached, with a time limit. It contains no fixed wait
- **No automatic retry**: a flow that fails is fixed or removed, not run again until it passes
- **One application per fixture**: flows that share state share one start; all others start a fresh application
- **Assert a result**: every flow ends with an assertion on what the user would see, and on the log
- **A budget**: the suite has a time budget in CI, set from the first runs

## The step in CI

The suite runs on the Windows job of `.github/workflows/build-and-test.yml`, after the unit tests.

- **Desktop session**: UI Automation needs an interactive desktop. That the hosted Windows runner offers one is expected and is confirmed by the first run
- **Result**: the screenshot, the log and the element tree of a failed flow are uploaded with the run
- **When it runs**: on every pull request, or on the nightly build only, is a detail for the owner

## How the milestones extend the suite

Each milestone that changes what the user sees adds its flows before it changes the code, on the line it works on.

| Milestone | Flows it adds |
| --- | --- |
| `H2` | A command that enables and disables, a notification and a message box |
| `H4` | The setup dialog of the simulator camera; device lists after the driver move |
| `H5` | Equipment panels, imaging, framing; autofocus once a focuser simulator is available |
| `H6` | The sequencer editor: add and move an instruction, undo and redo, a template, the target list |
| `H7` | The panel, the options page and the instruction of a test plugin |
| `M5` | Zoom, pan and the pixel peeper on the image panel |

## What the suite does not cover

The suite checks that the main paths work. Four things stay outside.

- **Appearance**: a flow does not compare pixels. Icons and survey tiles have their own pixel comparisons
- **Real devices**: the hardware passes of the core plugins stay with the testers
- **Logic in depth**: view model tests cover the cases; a flow covers one path through them
- **Performance**: the captures of the image pipeline plan measure it

## Details for the owner

Four details are proposed and not decided:

| Detail | Proposal |
| --- | --- |
| The start option for the data root | A documented option; it is also useful for a portable installation |
| Name of the test project | `NINA.Test.UI` |
| When the suite runs | On every pull request while it stays within its budget |
| The time budget | Set from the first 10 runs in CI |
