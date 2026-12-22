---
title: Which projects exist, what they target and how they reference each other
tags:
  - current-state
  - dependencies
  - projects
area: current-state
status: active
contentType: Reference
---

# Which projects exist, what they target and how they reference each other

Every NINA library that plugins reference targets `net10.0-windows` with WPF enabled, including the ones that contain no view. Two reference edges point the wrong way for a headless core: `NINA.Sequencer` and `NINA.Plugin` both reference `NINA.WPF.Base`. All counts are from `develop` at commit `d85f0ca44`.

## Target frameworks per project

The solution publishes 13 projects as packages, and 3 of them are already off the Windows target:

| Project | Target | WPF | C# files | XAML files | Published as a package |
| --- | --- | --- | ---: | ---: | --- |
| `NINA.Core` | `net10.0-windows` | Yes | 262 | 2 | Yes |
| `NINA.Profile` | `net10.0-windows` | Yes | 71 | 0 | Yes |
| `NINA.Astrometry` | `net10.0-windows` | Yes | 57 | 0 | Yes |
| `NINA.Image` | `net10.0-windows` | Yes, plus Windows Forms | 68 | 0 | Yes |
| `NINA.MGEN` | `netstandard2.0` | No | 76 | 0 | Yes |
| `NINA.Equipment` | `net10.0-windows` | Yes | 309 | 0 | Yes |
| `NINA.PlateSolving` | `net10.0-windows` | Yes | 27 | 0 | Yes |
| `NINA.Sequencer` | `net10.0-windows` | Yes | 304 | 40 | Yes |
| `NINA.CustomControlLibrary` | `net10.0-windows` | Yes | 20 | 10 | Yes |
| `NINA.WPF.Base` | `net10.0-windows` | Yes | 150 | 37 | Yes |
| `NINA.Plugin` | `net10.0-windows` | Yes | 25 | 0 | Yes |
| `nikoncswrapper` | `netstandard2.0` | No | 10 | 0 | Yes |
| `NINA.Sequencer.Generators` | `netstandard2.0` | No | 6 | 0 | Yes |

The release workflow packs these projects one by one (`.github/workflows/build-and-release.yml:254-266`). The application project `NINA` adds 194 C# files and 106 XAML files and is not a package.

A `netstandard2.0` target does not make a project platform-neutral. `NINA.MGEN` references `System.Drawing.Common` and calls `kernel32`, and `nikoncswrapper` loads Nikon modules through `kernel32`, see [equipment-and-solver-inventory](equipment-and-solver-inventory.md).

## Project references

The reference graph has 5 levels. An arrow means "references":

```mermaid
graph TD
  Profile[NINA.Profile] --> Core[NINA.Core]
  Astrometry[NINA.Astrometry] --> Profile
  Image[NINA.Image] --> Astrometry
  Equipment[NINA.Equipment] --> Image
  Equipment --> MGEN[NINA.MGEN]
  PlateSolving[NINA.PlateSolving] --> Equipment
  CCL[NINA.CustomControlLibrary] --> Core
  WpfBase[NINA.WPF.Base] --> PlateSolving
  WpfBase --> CCL
  Sequencer[NINA.Sequencer] --> WpfBase
  Plugin[NINA.Plugin] --> Sequencer
  App[NINA] --> Plugin
```

The graph shows direct edges that define the order; each project also references the ones further down. Three facts matter for the plan:

- **`NINA.WPF.Base` sits below the sequencer**: the sequencing engine cannot be headless while it references a WPF library
- **`NINA.Plugin` sits above everything**: a plugin that references the `NINA.Plugin` package receives every library, including the WPF ones
- **`NINA.Core` references nothing**: it is the first project that has to change, and every other project inherits its target

## What the application project owns

The dependency injection composition is in the application project. `NINA/Utility/IoCBindings.cs` holds 112 service registrations, and no library can build the service graph without it.

The application also owns the native binaries. `NINA/External/x64` has 27 folders, 21 of them vendor driver folders, and `NINA/NINA.csproj` copies them into the output. There is no `x86` folder.

## Where the numbers come from

Counts of files and references come from the project files and from a file scan that excludes `bin` and `obj`. [windows-dependency-classes](windows-dependency-classes.md) lists the search patterns behind every dependency count in this vault.
