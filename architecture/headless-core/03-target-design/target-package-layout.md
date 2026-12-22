---
title: How the packages are laid out in version 4
tags:
  - target-design
  - packages
  - layering
area: target-design
status: active
contentType: Conceptual
---

# How the packages are laid out in version 4

Version 4 has three groups of assemblies. Headless assemblies target `net10.0`, or `netstandard2.0` where they do today, and hold everything that runs without a UI, including view models and the plugin loader. Windows-layer assemblies target `net10.0-windows` and hold views, WPF helpers and Windows platform services. Core plugins hold the Windows-only drivers. A headless assembly never references one of the other two groups, and the target framework enforces that at compile time. Names follow decision HD14 in [headless-decision-log](../02-decisions/headless-decision-log.md).

## The groups

Thirteen assemblies are headless and 6 belong to the Windows layer. Core plugins are a third group, one assembly per driver family:

| Assembly | Group | Content |
| --- | --- | --- |
| `NINA.PixelCore` | Headless | Pixel algorithms, defined in the image pipeline vault |
| `NINA.Core` | Headless | Utilities, logging, localization, models, database, seams |
| `NINA.Profile` | Headless | Profiles and typed settings |
| `NINA.Astrometry` | Headless | Coordinates, astronomy math, catalogs |
| `NINA.Image` | Headless | Image data, file formats, pipeline contracts |
| `NINA.MGEN` | Headless | MGEN protocol, retargeted to `net10.0` to use `NINA.PixelCore` and `NINA.Core` neutral types |
| `NINA.Equipment` | Headless | Device contracts, mediator interfaces, portable drivers, simulators |
| `NINA.PlateSolving` | Headless | Solver orchestration and portable solvers |
| `NINA.Application` | Headless | Mediator implementations, services, view models |
| `NINA.Sequencer` | Headless | Engine, entities, serialization |
| `NINA.Sequencer.Generators` | Headless | Roslyn generator, unchanged on `netstandard2.0` |
| `NINA.Plugin` | Headless | Loader, manifest, plugin contracts |
| `NINA.Composition` (working name) | Headless | Thin headless service registration above `NINA.Plugin` (decision HD17) |
| `NINA.Core.WPF` | Windows | Converters, validation rules, message box and notification windows, window service |
| `NINA.Core.Windows` (working name) | Windows | Windows platform services: USB watcher, serial port descriptions, file unblocking |
| `NINA.CustomControlLibrary` | Windows | Controls and themes |
| `NINA.WPF.Base` | Windows | Shared views, astrometry converters, resources, behaviors, WPF conversion helpers |
| `NINA.Sequencer.WPF` | Windows | Sequencer views, templates, editor journal |
| `NINA` | Windows | Executable, Windows composition, shell |
| Core plugins | Plugin | ASCOM COM, one per vendor SDK family, MetaGuide; PinPoint and the Cygwin-based solver are open, see [headless-open-questions](../05-open-items/headless-open-questions.md); `nikoncswrapper` moves into the Nikon plugin |

## The reference rule

Headless assemblies form an acyclic chain with two additions: `NINA.Application` sits below `NINA.Sequencer`, and `NINA.Composition` (working name) sits above `NINA.Plugin`. `NINA.Astrometry` and `NINA.MGEN` reference `NINA.PixelCore` for neutral image buffers, while `HttpDownloadImageRequest` moves from `NINA.Core` to `NINA.Image` (or returns raw `byte[]` in `NINA.Core`) so `NINA.Core` stays at the base without referencing `NINA.PixelCore`.

```mermaid
graph TD
  Profile[NINA.Profile] --> Core[NINA.Core]
  Astrometry[NINA.Astrometry] --> Profile
  Astrometry --> PixelCore[NINA.PixelCore]
  Image[NINA.Image] --> Astrometry
  Image --> PixelCore
  Mgen[NINA.MGEN] --> PixelCore
  Mgen --> Core
  Equipment[NINA.Equipment] --> Image
  Equipment --> Mgen
  PlateSolving[NINA.PlateSolving] --> Equipment
  Application[NINA.Application] --> PlateSolving
  Sequencer[NINA.Sequencer] --> Application
  Plugin[NINA.Plugin] --> Sequencer
  Composition[NINA.Composition] --> Plugin
  CoreWpf[NINA.Core.WPF] --> Core
  CoreWin[NINA.Core.Windows] --> Core
  WpfBase[NINA.WPF.Base] --> Application
  WpfBase --> CoreWpf
  SeqWpf[NINA.Sequencer.WPF] --> Sequencer
  SeqWpf --> WpfBase
  CorePlugins[Core plugins] --> Plugin
  App[NINA] --> Composition
  App --> SeqWpf
  App --> CoreWin
```

Four rules keep the graph this way:

- **Direction**: a Windows-layer assembly may reference a headless one, never the reverse
- **No project reference to a core plugin**: the application finds core plugins through the loader, not through a reference
- **No WPF in platform services**: `NINA.Core.Windows` is Windows-only because of the operating system; it references no view assembly
- **One composition point**: `NINA.Composition` (working name) sits above `NINA.Plugin` and exposes `AddNinaHeadlessServices` (working name) per decision HD17; the `NINA` executable calls it alongside the Windows-layer and WPF seam registrations

[enforcement-and-linux-ci](enforcement-and-linux-ci.md) turns the rules into build checks.

## Where today's content goes

Each project divides along the classes in [windows-dependency-classes](../01-current-state/windows-dependency-classes.md):

| Today | Stays headless | Moves |
| --- | --- | --- |
| `NINA.Core` | Models, utilities, logging, `Loc`, database, seams | About 120 files to `NINA.Core.WPF`: converters, validation rules, notification and message box windows, window service, `LocExtension`; `HttpDownloadImageRequest` moves to `NINA.Image` (or returns raw `byte[]` in `NINA.Core`) |
| `NINA.Astrometry` | Math, catalogs, models (references `NINA.PixelCore` for `SkyObjectBase.Image`) | 6 converters to `NINA.WPF.Base` (all 6 call `NINA.Astrometry.AstroUtil`, which keeps `NINA.Core.WPF` referencing only `NINA.Core`) |
| `NINA.MGEN` | Protocol retargeted to `net10.0` using `NINA.PixelCore` and `NINA.Core` neutral types | `System.Drawing` display and LED types removed |
| `NINA.Equipment` | Contracts, Alpaca, network and serial devices | ASCOM COM and vendor SDK drivers to core plugins; 3 converters to the Windows layer |
| `NINA.WPF.Base` | About 100 files as `NINA.Application`: mediators, view models, autofocus math, survey logic | Views, resources, behaviors, plot control and browser stay |
| `NINA.Sequencer` | Engine, entities, controllers, serialization | 65 files and 40 XAML files to `NINA.Sequencer.WPF` |
| `NINA.Plugin` | Loader, manifest, contracts | The merge of plugin resources into the application |

## Packages for plugin authors

A plugin author references one of 2 entry packages (working names):

- **`NINA.Plugin`**: the headless chain; enough for sequence entities, device providers, solvers and view models
- **`NINA.Plugin.WPF`**: adds the Windows-layer view assemblies; needed for templates, dockable panels and options pages

A headless plugin assembly references the first only. [headless-plugin-system](headless-plugin-system.md) describes how a plugin divides its own assemblies.

## Names and namespaces

Version 4 may rename anything (decision HD6). This design changes names only where a change says something:

- **Types that move between assemblies keep their namespace** unless the namespace is wrong for the new place, which limits the edits in plugin source code to package references and XAML assembly names
- **`NINA.Sequencer` keeps its assembly name and entity namespaces**, because stored sequences contain them and stay compatible with 3.x (decision HD11)
- **New assemblies use the suffix `.WPF` for views and `.Windows` for operating-system code**
