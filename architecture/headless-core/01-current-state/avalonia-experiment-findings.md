---
title: What the Avalonia experiment branch shows about coupling
tags:
  - current-state
  - avalonia
  - branches
area: current-state
status: active
contentType: Reference
---

# What the Avalonia experiment branch shows about coupling

The branch `experiments/avalonia` adds a second user interface on top of the existing libraries with small changes to them. To do so it has to start a hidden WPF application on Windows, because view models and plugins need WPF resources to exist. The branch is out of scope for this plan (decision HD4 in [headless-decision-log](../02-decisions/headless-decision-log.md)); it is recorded here as evidence of where the coupling sits.

## What the branch contains

The branch is 1 commit (`4b1810dfd`) with 176 changed files on an older base of `develop`. It adds 5 projects:

| Project | Files | Role |
| --- | ---: | --- |
| `NINA.Avalonia` | 124 | A second executable with views written for Avalonia |
| `NINA.Sequencer.Avalonia` | 14 | Sequencer views for Avalonia |
| `NINA.Avalonia.Controls` | 8 | Shared controls |
| `NINA.Avalonia.Test` | 8 | Tests |
| `NINA.Application` | 4 | A shared bootstrap that both executables use |

Every new project targets `net10.0-windows`. Nothing on the branch targets plain `net10.0` or another operating system.

## How it shares code with the WPF application

The branch reuses the complete view-model graph. Three mechanisms make that work:

- **A shared bootstrap**: `experiments/avalonia:NINA.Application` references the WPF application project and returns the existing main view model
- **A resource-only WPF application**: the bootstrap starts a WPF `Application` object without a window, so that geometry resources and resource dictionaries exist for view models and plugins
- **New views, old view models**: the Avalonia views bind to the unchanged view models

The plugin loader gains a second kind of contribution, a descriptor that names an Avalonia view and its view model. It keeps composing WPF resource dictionaries.

## What the branch states as its goal

The architecture notes on the branch describe the WPF bridge as temporary. They state that it is removed once the public contracts have toolkit-neutral replacements, and that plugin UI written for WPF is not shown in the Avalonia application.

## What it shows about coupling

The experiment confirms 3 findings of this vault from a different direction:

- **View models are close to toolkit-neutral**: a second UI can bind to them
- **The remaining tie is resources**: icons as WPF geometry and templates as WPF resource dictionaries force a WPF application to exist, see [sequencer-inventory](sequencer-inventory.md) and [plugin-system-inventory](plugin-system-inventory.md)
- **A UI contribution can be a descriptor**: the loader can hand a UI layer a description of what a plugin contributes without composing UI types itself

## What this plan takes from it

This plan delivers what the branch names as the condition for removing its bridge: contracts without WPF types. Two design points draw on the branch:

- **Icons as data**: decision HD15 replaces the geometry type on the contracts with neutral path data, which a UI other than WPF can draw
- **UI contributions outside the headless loader**: [headless-plugin-system](../03-target-design/headless-plugin-system.md) separates what a plugin does from what it shows

A cross-platform UI itself stays a later project.
