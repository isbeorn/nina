---
title: "H5: the application layer divides into NINA.Application and NINA.WPF.Base"
tags:
  - milestones
  - h5
  - application-layer
area: milestones
status: active
contentType: How-to
---

# H5: the application layer divides into NINA.Application and NINA.WPF.Base

H5 creates the headless application layer. Mediators, services and view models leave `NINA.WPF.Base` and the executable project for the `net10.0` assembly `NINA.Application`. Full headless service registration (`AddNinaHeadlessServices`, working name) lives in `NINA.Composition` above `NINA.Plugin` and completes in [h7-plugin-system](h7-plugin-system.md) (decision HD17 in [headless-decision-log](../02-decisions/headless-decision-log.md)); in H5, `NINA.Application` exposes its own mediator and view-model registrations so the simulated sequence test connects devices through mediators on Linux. Its work items, with the checks that complete each one, are tracked in [h5-work-items](../../work-items/h5/h5-work-items.md).

## Goal

Everything the sequencer and plugins need from the application layer is headless, and a test on Linux can compose and use it.

## Entry criteria

One criterion: H4 is done.

## Deliverables

Seven deliverables, designed in [headless-application-layer](../03-target-design/headless-application-layer.md) and [replaceable-clock](../03-target-design/replaceable-clock.md):

- **`NINA.Application`**: the project opens early in stage 1 (V63), and then takes about 100 logic files from `NINA.WPF.Base`, see [application-layer-inventory](../01-current-state/application-layer-inventory.md), and the service implementations from the executable project that a headless run needs
- **View models without WPF**: images as buffers, `SkySurvey` JPEG encoding, resizing and mosaic compositing on `Magick.NET-Q16` (decision HD31), plot data as series, dispatcher through the seam, public lifecycle and sequence-control APIs (decision HD20)
- **Upward sequencer links inverted**: `FlatWizardVM`, `SkyAtlasVM` and `FramingAssistantVM` invert their `NINA.Sequencer` dependencies behind interfaces or defer composition to `NINA.Composition` in H7
- **Small seams**: clipboard and browser, with defaults (file dialogs are already in H2)
- **Clock**: devices, solvers and the application layer take time, waits and timers from the clock
- **`NINA.WPF.Base` as a view assembly**: views, resources, behaviors, astrometry converters and conversion helpers only
- **Application-layer registration and simulated sequence**: `NINA.Application` exposes its mediator and view-model registration extension (consumed by `NINA/Utility/IoCBindings.cs` now and by `NINA.Composition` in H7 per decision HD17), and the Linux simulated-sequence test takes an exposure through the imaging mediator

## Exit gates

H5 is done when 4 things hold:

- **Target**: `NINA.Application` targets `net10.0`; the dependency report shows 0 for it
- **No logic left behind**: `NINA.WPF.Base` and the executable contain no mediator and no view model that a headless package needs
- **Headless application composition on Linux and Windows**: `NINA/Utility/IoCBindings.cs` and the Linux simulated-sequence test share the `NINA.Application` registration helper, and the Linux test takes a simulated exposure through the imaging mediator without the application project (full headless registration including `NINA.Sequencer` and `NINA.Plugin` completes in `NINA.Composition` during H7, decision HD17)
- **WPF application**: equipment panels, imaging, autofocus and framing work as before, checked with the existing tests and by hand

## Risks

- **Circular needs**: a view model that needs a view-layer service forces a new seam; each case is listed when found
- **Overlap with the image pipeline plan**: both plans rework imaging view models in this assembly; the work is scheduled together, see HR9 in [headless-risks](../05-open-items/headless-risks.md)
