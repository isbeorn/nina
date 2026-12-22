---
title: How the application layer divides into headless logic and WPF views
tags:
  - target-design
  - application-layer
  - composition
area: target-design
status: active
contentType: Conceptual
---

# How the application layer divides into headless logic and WPF views

`NINA.WPF.Base` holds two different things today: the application's logic layer, which the sequencer and every plugin depend on, and shared WPF views. Version 4 separates them. Mediators, services and view models move into the headless assembly `NINA.Application` (decision HD14 in [headless-decision-log](../02-decisions/headless-decision-log.md)). Views, resources and behaviors stay in `NINA.WPF.Base`. A thin composition assembly above `NINA.Plugin` (`NINA.Composition`, working name) registers the full headless graph (decision HD17).

## What moves into the headless assembly

About 100 of the files in `NINA.WPF.Base` are logic, see [application-layer-inventory](../01-current-state/application-layer-inventory.md):

| Content | Files today | Target |
| --- | ---: | --- |
| Mediator implementations | 16 | `NINA.Application` |
| Mediator and view-model interfaces | 27 | `NINA.Application`, or `NINA.Equipment` beside the device contracts |
| Equipment view models and choosers | 30 | `NINA.Application` |
| Autofocus, flat and imaging view-model logic | About 20 | `NINA.Application` |
| Sky survey download and cache logic | About 10 | `NINA.Application` |
| Views, resources, behaviors, plot control, browser | The rest | `NINA.WPF.Base` |

The 12 types that the sequencer takes from this layer, such as `IImageSaveMediator` and `IImageHistoryVM`, all move down. `NINA.Sequencer` then references `NINA.Application` and no view assembly.

Service implementations that live in the executable project today move too, where a headless run needs them. Of the 74 typed registrations in `IoCBindings.cs`, 26 name a class in the executable project and 48 a class in a library.

Device lifecycle and sequence-control operations (connect, disconnect, rescan, sequence load, start and stop) are exposed on public headless service and mediator contracts (decision HD20), so API and remote-control plugins do not reflect into private mediator `handler` fields. Operational status view models (such as plate-solving status and meridian flip progress) expose typed state and events so headless runs do not depend on modal windows.

## A view model is headless code

A view model in version 4 follows 4 rules:

- **Allowed**: `INotifyPropertyChanged`, `ICommand`, observable collections and the seams from [ui-seams](ui-seams.md)
- **Not allowed**: any type from a UI framework, static access to the application object, or a reference to a view
- **Threading**: a view model does not assume the UI thread; it uses the dispatcher seam where order matters
- **Generators**: new and reworked view models use the `CommunityToolkit.Mvvm` generators

The rules make a view model testable on Linux and usable by a UI other than WPF.

## Where logic has WPF in it today

The inventory found WPF inside logic classes at specific places, plus upward references into `NINA.Sequencer`. Each has a defined answer:

- **Images on view models**: sky survey, plate solve status and autofocus charts hold pixel buffers or data points; `SkySurvey` uses `Magick.NET-Q16` (decision HD31) for headless JPEG encoding, resizing and mosaic compositing while the view layer draws
- **Plot models**: view models expose data series; the OxyPlot model is built in the view layer
- **Clipboard, file dialogs and browser**: file dialogs use the `H2` file-dialog seam; clipboard and browser sit behind small seams with defaults that fail or do nothing
- **Dispatcher use**: through the dispatcher seam
- **Upward `NINA.Sequencer` references**: `FlatWizardVM`, `SkyAtlasVM` and `FramingAssistantVM` invert their sequencer dependencies behind interfaces or compose them in `NINA.Composition` so `NINA.Application` stays below `NINA.Sequencer`

## Thin service registration in `NINA.Composition`

Full headless service registration lives in a thin composition assembly above `NINA.Plugin` (working name `NINA.Composition`) exposing `AddNinaHeadlessServices` (working name, decision HD17). `NINA/Utility/IoCBindings.cs` registers types from `NINA.Sequencer` and `NINA.Plugin` (`IMessageBroker`, `ISymbolBroker`, `ITemplateLinkResolver`, `ISequenceMediator`, `ISequenceNavigationVM` and `IPluginLoader`) that `NINA.Application` cannot reference without a circular dependency. Placing the composition assembly above `NINA.Plugin` keeps the dependency graph acyclic while leaving UI seams, Windows platform services and shell views for the host to register.

- **WPF application**: `NINA/Utility/IoCBindings.cs` calls `AddNinaHeadlessServices` and adds WPF seam implementations, Windows platform services and shell views
- **Linux simulated-sequence test**: calls the same extension and supplies default seams, with no duplicated registration list
- **Future non-WPF hosts**: consume the official headless packages and compose the runtime through the same method

This replaces the earlier proposals to keep registrations only in the executable or in `NINA.Application`, and closes registration drift between the application container and the headless test (retired risk HR12).

## What the application project keeps

The `NINA` executable keeps 4 responsibilities:

- **Shell**: main window, docking, options pages
- **Windows composition**: calls `AddNinaHeadlessServices` from `NINA.Composition` and registers views, WPF seam implementations and Windows platform services
- **Host services**: single-instance handling, updates, crash reporting
- **WPF seam implementations**: unless they are shared with plugins, in which case they live in `NINA.Core.WPF`

## Tests

Tests for mediators and view models move to the headless test project and run on both systems. Tests that construct a view stay in the Windows test project, see [enforcement-and-linux-ci](enforcement-and-linux-ci.md).
