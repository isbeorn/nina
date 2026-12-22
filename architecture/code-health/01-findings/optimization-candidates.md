---
title: Optimization candidates outside the image pipeline
tags:
  - findings
  - performance
  - code-health
area: findings
status: active
contentType: Reference
---

# Optimization candidates outside the image pipeline

The survey found about 20 places outside the image pipeline where the code does more work than the task needs. None of them is measured: every entry is a candidate from reading the source, with the measurement that would confirm it. The pattern behind most of them is work that runs on a timer whether or not anybody needs the result. Startup, device polling, sequence validation and logging are the 4 areas with structural candidates. The image pipeline has its own measured plan, which starts at [00-Index](../../image-pipeline/00-Index.md).

## How to read this page

A candidate becomes a finding only after a measurement. Each entry therefore says how to confirm it, and [code-health-roadmap](../04-milestones/code-health-roadmap.md) places the measurements before any change. "Structural" means the cost comes from how a subsystem is built; "local" means one place.

## Work that runs on a timer without a consumer

Seven timers run for the whole life of the application:

| Location | Interval | What runs | Kind |
| --- | --- | --- | --- |
| `NINA/ViewModel/Sequencer/Sequence2/Sequence2VM.cs:286-298` | 5 s | `Validate` on the whole sequence tree, whether or not the sequencer is visible or running | Structural |
| `NINA.Sequencer/Logic/SymbolBroker.cs:176` and `:683-707` | 3 s | Sun and moon position, sidereal time and a process lookup for the uptime (`:705`) | Local |
| `NINA.Sequencer/SymbolController.cs:34` and `:64-117` | 5 s | Copy and sort of every symbol, then a search per key | Structural |
| `NINA.Sequencer/Conditions/ConditionWatchdog.cs:58` | 5 s per condition | One task per condition in the tree | Structural |
| `NINA/ViewModel/Sequencer/SimpleSequence/SimpleSequenceVM.cs:190-195` | 1 s | Estimated end time | Local |
| `NINA.WPF.Base/ViewModel/Equipment/Camera/CameraVM.cs:513-660` | Poll interval | About 20 hardware reads and about 25 property writes per poll, and a broadcast to all consumers even when nothing changed (`:505`, `:581`) | Structural |
| `NINA.Astrometry/NighttimeData.cs:54` | 30 s | Raises time properties for charts | Local |

- **Confirm**: count calls and time per tick for 60 s with an idle application, a connected simulator and a sequence of 300 items
- **Note**: the setters of `CameraInfo` compare before they notify; the broadcast and the chart history do not. The other 9 device view models follow the camera's pattern

## Startup

Four candidates sit before the main window is usable:

- **Eager view models**: `NINA/CompositionRoot.cs:44-113` builds about 16 root view models one after the other on the UI thread, and initializes the Canon SDK (`:61`), before the window shows. Sky atlas, flat wizard, framing and options are candidates to build on first use. Structural
- **Work before composition**: `NINA/App.xaml.cs:129-236` loads settings and the profile and refreshes the jump list first. Structural
- **Saved targets**: `NINA.Sequencer/TargetController.cs:102-235` deserializes every saved target file at start, each with its containers, watchdogs and validation; `TemplateController.cs:91` does the same for templates. Structural
- **A WMI query for the log header**: `NINA.Core/Utility/Logger.cs:95-104` queries `Win32_ComputerSystem` on the first log call. Local

- **Confirm**: `NINA.Benchmark/Measure-Startup.ps1` measures time to the first rendered window; a trace of the UI thread shows the share of each view model. Run it with 200 saved targets

The plugin load is already off this path. It is sequential (`NINA.Plugin/PluginLoader.cs:330-333`), and [settings-store](../../headless-core/03-target-design/settings-store.md) removes one reason for that.

## Sequencer

Three candidates scale with the size of a sequence:

- **Validation on attach**: `NINA.Sequencer/Container/SequenceContainer.cs:226-262` validates every item, condition and trigger of a container each time its parent changes. Building a container of n items can cost n squared validations; the deserialization scope defers a part. Structural
- **Serialization**: `NINA.Sequencer/Serialization/SequenceJsonConverter.cs:46` and `:67` read the whole file as a string and look up converters and factories by linear search (`SequencerFactory.cs:151-163`). Structural, and bound by decision HD11: the format stays
- **Caches that only grow**: `NINA.Sequencer/Logic/UserSymbol.cs:59` keeps containers as keys of a static dictionary. Local

- **Confirm**: a counter in `Validate` while loading and editing a sequence of 500 items; a memory snapshot after opening and closing 20 sequences

## Logging

The logger does work for output nobody reads:

- **Console sink**: `NINA.Core/Utility/Logger.cs:51` formats every event for a console that a windowed application does not have
- **Synchronous file sink**: `:53-61` writes unbuffered on the calling thread
- **Eager formatting**: 446 `Logger.Trace` and `Logger.Debug` calls build an interpolated string before the level is checked; 1 place asks `Logger.IsEnabled` first

- **Confirm**: a benchmark of `Logger.Trace` at level `Info`, and a count of trace and debug calls per second during a sequence run

## Data access and network

Four candidates concern the database, files and HTTP:

- **Sky atlas search**: `NINA/ViewModel/SkyAtlasVM.cs:402-585` with `NINA.Astrometry/DatabaseInteraction.cs:439-580` loads all matching rows, builds an object per row and filters, sorts and pages in memory. Structural
- **Survey cache index**: `NINA.WPF.Base/SkySurvey/CacheSkySurvey.cs:33-60` keeps the index as one XML document, scans it per render and saves it whole after each addition. Structural
- **One HTTP client per request**: `NINA.Core/Utility/Http/HttpGetRequest.cs:51` and 6 more places create a client for every call, so no connection is reused. Structural
- **Image history**: `NINA/ViewModel/ImageHistory/ImageHistoryVM.cs:240-300` keeps every point of a session with its statistics and searches it linearly per frame. The owner set a cap aside as out of scope for the image pipeline plan; the retained histogram is the part that grows

- **Confirm**: time and memory of an unfiltered search on the full catalog; framing render time with 1,000 cached tiles; a heap snapshot after 2,000 frames

## What already has numbers

`NINA.Benchmark` covers 3 areas: sky map rendering, target and horizon prediction, and the start of the published application. No benchmark exists for polling, sequence validation, serialization, the symbol broker, logging, the catalog search or HTTP.

## What a static survey cannot tell

Five costs need a running application:

- **Device reads**: what a property read costs per driver, which is the likely main part of a poll
- **Startup shares**: the timings in `CompositionRoot` use `Debug.Print` and are absent from a release build
- **XAML**: binding, converter and chart redraw cost
- **Subscriptions**: 105 subscriptions to mediator and profile events stand against 96 removals; whether the difference leaks needs a heap snapshot
- **Thread pool**: contention from the watchdog and poll tasks
