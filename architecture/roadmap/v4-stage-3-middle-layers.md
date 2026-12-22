---
title: Roadmap entries for version 4, stage 3, middle layers
tags:
  - roadmap
  - version-4
  - stage-3
area: roadmap
status: active
contentType: Reference
---

# Roadmap entries for version 4, stage 3, middle layers

Twenty-six entries convert the middle of the reference chain: the image library, devices and solvers, and the application layer. Three tracks run in this stage. The frame pipeline, display and image events finish the image pipeline plan's contract work. The device contracts change once for async operations, typed failures and the new device state. Then the 3 layers become headless in the order of the reference chain. Each entry is meant to be one pull request. [00-Roadmap-Index](00-Roadmap-Index.md) has the status of every entry.

## Frame pipeline, display and image events

Six entries cover milestones `M4`, `M5` and `M6`.

### V26: Frame pipeline service with pooled, leased frames

- **Scope**: the pipeline service in `NINA.Application`, the entry points designed for it, pooled frame buffers with leases, and the hand-off to presentation
- **Sources**: [m4-frame-pipeline-and-save-decoupling](../image-pipeline/05-milestones/m4-frame-pipeline-and-save-decoupling.md); [memory-and-buffer-ownership](../image-pipeline/04-target-design/memory-and-buffer-ownership.md)
- **Depends on**: V23, V63
- **Size**: L
- **Done when**: a capture shows prepare, save and display running from one leased frame, with the allocation numbers under the gate threshold

### V27: Block-wise FITS writer and per-frame diagnostics

- **Scope**: the writer that streams a frame in blocks, and the diagnostics record per frame
- **Sources**: [m4-frame-pipeline-and-save-decoupling](../image-pipeline/05-milestones/m4-frame-pipeline-and-save-decoupling.md)
- **Depends on**: V26, P10
- **Size**: M
- **Done when**: saved files equal the reference hashes from P10, and the exit gates of `M4` hold

### V28: Viewport image panel on a region renderer

- **Scope**: the region renderer in the pixel core and the image panel as a viewport using `Bgr32`/`Pbgra32` WPF buffers and a proxy ceiling that downscales on 1440p and 4K screens; verified against off-screen rendered reference buffers
- **Sources**: [m5-display-proxy-and-ui-thread](../image-pipeline/05-milestones/m5-display-proxy-and-ui-thread.md); [display-and-ui-thread](../image-pipeline/04-target-design/display-and-ui-thread.md)
- **Depends on**: V25, V26
- **Size**: L
- **Done when**: zooming into a full-resolution frame shows frame pixels, and the UI thread time per frame is under the gate threshold

### V29: Inspection features, thumbnails and history on the viewport

- **Scope**: inspection features on frame regions, the flat wizard on the viewport in place of `ImageControl.Image`, thumbnails from the proxy, and history updates posted to the UI thread
- **Sources**: [m5-display-proxy-and-ui-thread](../image-pipeline/05-milestones/m5-display-proxy-and-ui-thread.md)
- **Depends on**: V28
- **Size**: M
- **Done when**: the exit gates of `M5` hold

### V30: Image events per subscriber with neutral payloads

- **Scope**: a bounded queue per `ImageSaved` subscriber with a logged drop at the limit; per-delivery scoped views and async-safe subscription (preventing `async void` lifetime races); event payloads without WPF types (including removing `BeforeImageSavedEventArgs.ImagePrepareTask`); handlers called on a background thread; event boundaries across image, device and plugin events (C2-06)
- **Sources**: [m6-event-fan-out-and-neutral-contracts](../image-pipeline/05-milestones/m6-event-fan-out-and-neutral-contracts.md); decision CD26 in [code-health-decision-log](../code-health/02-decisions/code-health-decision-log.md)
- **Depends on**: V26
- **Size**: L
- **Done when**: a handler that never returns does not delay saving or other subscribers in a test

### V31: Render operation and annotator contract, and `IRenderedImage` leaves

- **Scope**: the render operation, the UI viewport overlay annotator contract (with optional `Magick.NET-Q16` pixel rasterization per HD31), two-way conversion helpers in the WPF layer, TIFF saving and TIFF, PNG, JPEG and GIF decoding on `Magick.NET-Q16` in place of the last bitmap callers, the coverage check against the complete removal list from P06, and the entries for plugin authors
- **Sources**: decision D26 in [decision-log](../image-pipeline/03-decisions/decision-log.md); decision HD31 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [m6-event-fan-out-and-neutral-contracts](../image-pipeline/05-milestones/m6-event-fan-out-and-neutral-contracts.md)
- **Depends on**: V25, V28, V30, P06
- **Size**: L
- **Done when**: the exit gates of `M6` hold and every member on the removal list has a recorded replacement

## Device contracts

Six entries change what a driver and a caller see. They need the failure contract from stage 2 and can run beside the pipeline track. V32 is divided by device kind and not into contract and driver work, because the solution has to build after each merge: a changed interface takes its simulators, drivers, core plugins and callers with it. V34 and V35 then move the core plugins onto the worker.

### V32a: Device connection model and the camera contract

- **Scope**: the connection owner with its 5 states and the snapshot; the worker per device with its command lane, because an async signature over a blocking SDK needs it from the start; the rules every device interface follows, with the device identity in every contract and event (decision HD33); the camera contract with the exposure request; simulator, Alpaca and ASCOM camera and the core plugin cameras adapted to the new signatures, so that the solution builds
- **Sources**: decisions CD16, CD23 and CD24 in [code-health-decision-log](../code-health/02-decisions/code-health-decision-log.md); [device-model](../headless-core/03-target-design/device-model.md); [async-and-threading-rules](../code-health/03-target-rules/async-and-threading-rules.md)
- **Depends on**: V16, V17, V66, P04, P21
- **Size**: XL
- **Done when**: the state tests of [device-model](../headless-core/03-target-design/device-model.md) that need no time limit and no stop lane pass with the simulator camera, and `ICamera` has no setter and no synchronous member that reaches hardware

### V32b: Contracts for mount, dome, rotator, guider and safety monitor

- **Scope**: the same rules for these 5 device kinds; roof or shutter and park are read back (decision CD19); drivers and callers adapted
- **Sources**: decisions CD16, CD19 and CD23; [device-model](../headless-core/03-target-design/device-model.md); [failure-handling-rules](../code-health/03-target-rules/failure-handling-rules.md)
- **Depends on**: V32a
- **Size**: L
- **Done when**: the 5 interfaces have no setter and no synchronous member that reaches hardware, and a wrong state read back fails the operation in a test

### V32c: Contracts for focuser, filter wheel, flat device, switch and weather

- **Scope**: the same rules for these 5 device kinds; the cover is read back (decision CD19); the failure test per simulator operation for all kinds
- **Sources**: decisions CD16, CD19 and CD23; [device-model](../headless-core/03-target-design/device-model.md); [failure-handling-rules](../code-health/03-target-rules/failure-handling-rules.md)
- **Depends on**: V32a
- **Size**: L
- **Done when**: no device interface has a synchronous member that waits for hardware, and each simulator operation fails with the typed exception when a failure is injected

### V33: Device poller with a time limit and a worker per device

- **Scope**: the poller with async reads, a time limit per cycle, safe start and stop, and consumers that do not run on the poll loop and are called on a background thread; time limits and the handling of stop calls for the worker of V32a, queued by default and sent at once only for a family with a hardware test (decision CD25); polls that are skipped while a command runs; poll and broadcast volume if the benchmark confirms the cost
- **Sources**: decisions CD24, CD25 and CD26; [device-model](../headless-core/03-target-design/device-model.md); [async-and-threading-rules](../code-health/03-target-rules/async-and-threading-rules.md); [optimization-candidates](../code-health/01-findings/optimization-candidates.md)
- **Depends on**: V32b, V32c, P12
- **Size**: L
- **Done when**: a device read that never returns does not block disconnect, and a slow consumer does not delay the next poll, an abort during a download ends the wait of the caller at once, and a poll during that download does not change the state, each in a test

### V34: Core plugins on the version 4 contracts, batch 1

- **Scope**: the vendor SDK families from P16 and P17 on the async contracts and the worker; sleeping loops in the drivers removed; the stop lane declared per family; nullable on project-wide with warnings as errors (CD3)
- **Sources**: [h4-equipment-and-solvers](../headless-core/04-milestones/h4-equipment-and-solvers.md); [async-and-threading-findings](../code-health/01-findings/async-and-threading-findings.md)
- **Depends on**: V33
- **Size**: L
- **Done when**: each plugin loads from the bundled location under the version 4 loader and one tester confirms connect, expose, abort and disconnect with the build of the pull request

### V35: Core plugins on the version 4 contracts, batch 2

- **Scope**: ToupTek-alike (evaluating code generation or dynamic native bindings across the 7 vendor P/Invoke type sets), Canon, Nikon, ASCOM COM and the remaining plugins (device chooser deduplication belongs in H5 / V42 because `*ChooserVM` lives in `NINA.WPF.Base` and P14 removes vendor creation on 3.x); nullable on project-wide with warnings as errors (CD3)
- **Sources**: [h4-equipment-and-solvers](../headless-core/04-milestones/h4-equipment-and-solvers.md); [legacy-and-outdated-code-findings](../code-health/01-findings/legacy-and-outdated-code-findings.md)
- **Depends on**: V33
- **Size**: L
- **Done when**: one tester per family confirms connect, operate, stop and disconnect with the build of the pull request, and the ToupTek-alike duplication decision is implemented and verified

## Image library, devices and solvers become headless

Six entries cover milestones [h3-image-library](../headless-core/04-milestones/h3-image-library.md) and [h4-equipment-and-solvers](../headless-core/04-milestones/h4-equipment-and-solvers.md).

### V36: NINA.Image becomes headless

- **Scope**: `net10.0` without WPF, GDI+ and Accord; FITS, XISF and 16-bit TIFF read/write on both systems; CFITSIO and LibRaw through the native loader; an answer for ExifTool, a Windows program that `BaseImageData` starts for the sensor temperature of raw files; the codecs that V31 moved to `Magick.NET-Q16` (revised decision HD31) proven on Linux
- **Sources**: [h3-image-library](../headless-core/04-milestones/h3-image-library.md)
- **Depends on**: V15, V18, V25, V31
- **Size**: L
- **Done when**: the file format tests pass on Linux and saved files equal the reference hashes

### V37: NINA.MGEN on neutral types, and nullable in the image layer

- **Scope**: `NINA.MGEN` retargeted to `net10.0` with display and LED state on neutral types without GDI+; project-wide `<Nullable>enable</Nullable>` with warnings as errors across `NINA.Image` and `NINA.MGEN` (revised decisions CD3 and CD27)
- **Sources**: [h3-image-library](../headless-core/04-milestones/h3-image-library.md); decisions CD3 and CD27
- **Depends on**: V36, V07
- **Size**: L
- **Done when**: the exit gates of `H3` hold and both projects build with project-wide nullable warnings as errors

### V38a: Driver code without WPF

- **Scope**: the USB device watcher as a platform service; setup dialogs through the dialog seam; neutral types in driver code; `SimulatorCamera` and `SafetyMonitorSimulator` moved out of `NINA.WPF.Base` and decoupled from `SkySurvey` and `OpenFileDialog`
- **Sources**: [h4-equipment-and-solvers](../headless-core/04-milestones/h4-equipment-and-solvers.md); [equipment-driver-packaging](../headless-core/03-target-design/equipment-driver-packaging.md)
- **Depends on**: V10, V11, V13, V32c
- **Size**: L
- **Done when**: `NINA.Equipment` has no WPF or `System.Drawing` type in a signature, and the simulators run without `NINA.WPF.Base`

### V38b: NINA.Equipment becomes headless

- **Scope**: `net10.0`; the first part of the simulated sequence, which connects a simulator camera and Alpaca devices on Linux (Linux core-plugin skipping is gated in H7 / V53a)
- **Sources**: [h4-equipment-and-solvers](../headless-core/04-milestones/h4-equipment-and-solvers.md); [equipment-driver-packaging](../headless-core/03-target-design/equipment-driver-packaging.md)
- **Depends on**: V34, V35, V37, V38a
- **Size**: L
- **Done when**: `NINA.Equipment` targets `net10.0` and the simulated sequence connects its devices on the Linux job

### V39: NINA.PlateSolving becomes headless

- **Scope**: `net10.0`; PinPoint and the Cygwin-based solver leave the headless package
- **Sources**: [h4-equipment-and-solvers](../headless-core/04-milestones/h4-equipment-and-solvers.md)
- **Depends on**: V38b
- **Size**: M
- **Done when**: the solver tests pass on Linux, and the open question on the 2 Windows-only solvers has its answer recorded

### V40: Nullable reference types in devices and solvers

- **Scope**: project-wide `<Nullable>enable</Nullable>` with warnings as errors across `NINA.Equipment` and `NINA.PlateSolving` (revised CD3 and CD27); the pinned threading analyzer rules (CD15) become errors in both
- **Sources**: decisions CD3, CD15 and CD27; [nullable-reference-types-plan](../code-health/03-target-rules/nullable-reference-types-plan.md)
- **Depends on**: V39, V07
- **Size**: XL
- **Done when**: the exit gates of `H4` hold and both projects build with project-wide nullable warnings as errors and pinned threading diagnostics as errors

## Application layer

Eight entries cover milestone [h5-application-layer](../headless-core/04-milestones/h5-application-layer.md) and the failure and startup work in the same code.

### V41a: Links from the application layer to the sequencer and to WPF imaging are cut

- **Scope**: upward `NINA.Sequencer` dependencies in `FlatWizardVM`, `SkyAtlasVM` and `FramingAssistantVM` are inverted or deferred to `NINA.Composition`; `SkySurvey` encoding, resizing and compositing move onto `Magick.NET-Q16` (HD31). No file changes its assembly
- **Sources**: decisions HD17 and HD31 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [headless-application-layer](../headless-core/03-target-design/headless-application-layer.md)
- **Depends on**: V36
- **Size**: L
- **Done when**: the logic files listed in [application-layer-inventory](../headless-core/01-current-state/application-layer-inventory.md) name no type of `NINA.Sequencer` and no WPF imaging type

### V41b: NINA.Application takes the logic layer

- **Scope**: about 100 logic files move out of `NINA.WPF.Base`, and the service implementations that a headless run needs move out of the executable project; the project switches to `net10.0`. The change is a move and is reviewed by pattern
- **Sources**: decisions HD14 and HD17 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [headless-application-layer](../headless-core/03-target-design/headless-application-layer.md)
- **Depends on**: V39, V41a, V63
- **Size**: XL
- **Done when**: `NINA.Application` targets `net10.0` without upward references to `NINA.Sequencer` or `NINA.Plugin`, and its application services register cleanly

### V42: View models without WPF, and NINA.WPF.Base holds views only

- **Scope**: images as buffers, plot data as series, the dispatcher through the seam; seams for clipboard and browser (file dialog seam landed in V10); shared enumeration across the device choosers (C5-08); the second part of the simulated sequence, which takes an exposure through the imaging mediator
- **Sources**: [headless-application-layer](../headless-core/03-target-design/headless-application-layer.md); [application-layer-inventory](../headless-core/01-current-state/application-layer-inventory.md)
- **Depends on**: V41b, V31
- **Size**: L
- **Done when**: `NINA.WPF.Base` contains views, resources, behaviors and conversion helpers only, and the simulated exposure passes on Linux

### V43: Mediator operations throw, and routines report their failures

- **Scope**: the mediator contracts lose their failure values; the meridian flip, dither, autofocus and centering routines follow the decided lines; guiding restarts on every exit path; notifications move to the boundaries
- **Sources**: decisions CD6, CD7, CD16 and CD17; [failure-handling-findings](../code-health/01-findings/failure-handling-findings.md)
- **Depends on**: V32b, V32c, V41b
- **Size**: L
- **Done when**: a test per operation shows that an injected failure fails the calling instruction, and no mediator method returns a failure value

### V44: Startup and timers follow use

- **Scope**: view models built on first use, saved targets and templates loaded on demand, and timers that run only while their view or sequence needs them. Each change is made only if its benchmark confirms the cost
- **Sources**: [optimization-candidates](../code-health/01-findings/optimization-candidates.md)
- **Depends on**: V41b, P12
- **Size**: M
- **Done when**: each startup and timer candidate has a measurement and a decision recorded

### V67: Devices, solvers and the application layer on the clock

- **Scope**: `NINA.Equipment` with its simulators and the poller, `NINA.Image`, `NINA.MGEN`, `NINA.PlateSolving` and `NINA.Application` take time, waits and timers from the clock; limits that guard real work stay on real time, each with its reason
- **Sources**: decision HD35 in [headless-decision-log](../headless-core/02-decisions/headless-decision-log.md); [replaceable-clock](../headless-core/03-target-design/replaceable-clock.md)
- **Depends on**: V66, V33, V41b
- **Size**: L
- **Done when**: the analyzer rule is an error in the 5 projects, and a simulated exposure of 300 seconds ends in under 10 seconds with a clock that runs 60 times faster

### V45: Catalog search and survey cache on measured numbers

- **Scope**: the sky atlas search with filtering and paging in the query, and the survey cache index. Each change is made only if its benchmark confirms the cost
- **Sources**: [optimization-candidates](../code-health/01-findings/optimization-candidates.md)
- **Depends on**: V41b, P12
- **Size**: M
- **Done when**: both candidates have a measurement and a decision recorded

### V46: Nullable reference types in the application layer

- **Scope**: project-wide `<Nullable>enable</Nullable>` with warnings as errors in `NINA.Application` (`NINA.WPF.Base` stays deferred past 4.0 and reported per CD3 and CD27); `async void` handlers and blocking getters cleaned up in the application layer (C3-05); the pinned threading analyzer rules (CD15) become errors in `NINA.Application`
- **Sources**: decisions CD3, CD15 and CD27; [nullable-reference-types-plan](../code-health/03-target-rules/nullable-reference-types-plan.md); [async-and-threading-rules](../code-health/03-target-rules/async-and-threading-rules.md)
- **Depends on**: V42, V43, V07
- **Size**: L
- **Done when**: the exit gates of `H5` hold, `NINA.Application` builds with project-wide nullable warnings as errors and pinned threading diagnostics as errors, and application-layer handlers and getters follow the async rules
