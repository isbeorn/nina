---
title: "H4: NINA.Equipment and NINA.PlateSolving become platform-neutral"
tags:
  - milestones
  - h4
  - equipment
area: milestones
status: active
contentType: How-to
---

# H4: NINA.Equipment and NINA.PlateSolving become platform-neutral

H4 switches the device layer and the solver library to `net10.0`. The Windows-only drivers are core plugins already when H4 starts, because that move happens on 3.x ([core-driver-plugins-in-3x](core-driver-plugins-in-3x.md)). What remains is the WPF and operating-system use inside the portable code: setup dialogs, images, the USB watcher and the Windows-only solvers. Its work items, with the checks that complete each one, are tracked in [h4-work-items](../../work-items/h4/h4-work-items.md).

## Goal

A host on Linux can list, connect and use simulators, Alpaca devices and network devices. The WPF application offers every device it offers today.

## Entry criteria

Two criteria:

- **H3 is done**
- **The core driver plugins exist** from the 3.x prework ([core-driver-plugins-in-3x](core-driver-plugins-in-3x.md))

## Deliverables

Nine deliverables, designed in [equipment-driver-packaging](../03-target-design/equipment-driver-packaging.md) and [device-model](../03-target-design/device-model.md):

- **`NINA.Equipment` on `net10.0`**: contracts, Alpaca, network and serial devices, simulators
- **Simulators decoupled from `NINA.WPF.Base`**: `SimulatorCamera` (`NINA.WPF.Base/Model/Equipment/MyCamera/Simulator/SimulatorCamera.cs`) and `SafetyMonitorSimulator` (`NINA.WPF.Base/Model/Equipment/MySafetyMonitor/Simulator/SafetyMonitorSimulator.cs`) move into `NINA.Equipment`, decoupling `SimulatorCamera` from `SkySurvey` and replacing `OpenFileDialog` with the H2 file-dialog seam so the Linux simulator test runs without `NINA.WPF.Base`
- **Device connection model**: one owner per connection with states, snapshot, worker and async contracts
- **Platform services**: USB device watcher with a Windows implementation in `NINA.Core.Windows` (working name) and a polling default
- **Setup dialogs through the dialog seam**: the device classes that remain in the headless package
- **Neutral types in driver code**: sizes, points and guider images
- **`NINA.PlateSolving` on `net10.0`**: PinPoint and the Cygwin-based solver leave the headless package; whether they become core plugins is listed in [headless-open-questions](../05-open-items/headless-open-questions.md)
- **Core plugins rebuilt on version 4 contracts**: each one targets the version 4 equipment contracts and loads on Windows
- **Simulated sequence, first part**: the test connects the simulator camera and Alpaca devices on Linux

## Exit gates

H4 is done when 5 things hold:

- **Target**: both projects target `net10.0` and the dependency report shows 0 for each
- **No vendor reference in headless code**: no headless assembly names a vendor SDK type
- **Device list unchanged on Windows**: the WPF application lists the same devices as the last 3.x build on a test machine with the same hardware and drivers
- **Linux**: simulators and Alpaca devices connect, expose and disconnect in the Linux job (skipping Windows-only core plugins in the headless loader is gated in [h7-plugin-system](h7-plugin-system.md))
- **License files**: `ThirdPartyLicensesView.xaml` and `3rd-party-licenses.txt` reflect any added or removed dependency

## Risks

- **Hardware coverage**: no CI run has real cameras or mounts; each core plugin is checked by nightly testers per vendor, as activity A4 on the board in [00-Roadmap-Index](../../roadmap/00-Roadmap-Index.md)
- **ASCOM packages**: if a shared ASCOM package pulls a Windows dependency into headless code, the Alpaca client needs its own thin implementation; H0 answers this
- **Hidden statics**: a provider that loads a vendor binary in a static initializer fails when it is only enumerated
