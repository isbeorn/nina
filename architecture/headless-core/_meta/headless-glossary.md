---
title: Terms as the headless core vault uses them
tags:
  - meta
  - glossary
area: meta
status: active
contentType: Reference
---

# Terms as the headless core vault uses them

This page fixes the meaning of the terms that the plan depends on. Where a term has a wider meaning elsewhere, the meaning here wins inside this vault.

## Goal terms

These terms define what the plan aims for:

- **Headless**: code that runs without a window, a UI thread, a UI framework or a logged-in desktop session
- **Platform-neutral**: an assembly that targets plain `net10.0` and calls no API that exists on Windows only
- **Headless boundary**: the set of packages that must be headless and platform-neutral, defined by decision HD1 in [headless-decision-log](../02-decisions/headless-decision-log.md)
- **Windows layer**: every assembly that stays on `net10.0-windows`, such as views, WPF controls and Windows-only drivers
- **Version 4**: the one major release that changes target frameworks, package layout and plugin-facing signatures together (HD3, HD5 to HD9)

## Dependency terms

These terms classify what ties code to Windows; [windows-dependency-classes](../01-current-state/windows-dependency-classes.md) defines them in full:

- **UI-only type**: a type that exists to serve a view, such as a value converter or a behavior
- **Entangled logic**: non-view code that touches a WPF type for a reason a neutral type could serve
- **Nominal dependency**: a file whose only WPF namespace is `System.Windows.Input`, used for `ICommand`
- **OS service**: an operating-system facility such as WMI, a window message or a named kernel object
- **Native library**: a non-managed library loaded through P/Invoke that is not part of the operating system
- **Persisted WPF type**: a WPF type whose serialized form is stored in a profile or another user file
- **Contract WPF type**: a WPF or GDI+ type in the signature of a public member that plugins use

## Design terms

These terms name parts of the target design:

- **Seam**: a neutral interface or hook that headless code calls and that the host fills, see [ui-seams](../03-target-design/ui-seams.md)
- **Platform service**: a seam for an OS service, with one implementation per operating system
- **Application layer**: mediators, services and view models that sit between the domain libraries and any UI, today inside `NINA.WPF.Base`
- **Core plugin**: a plugin maintained with NINA, bundled with the installer and updatable from the plugin repository; each holds the drivers of one vendor family, see [equipment-driver-packaging](../03-target-design/equipment-driver-packaging.md)
- **UI contribution**: what a plugin adds to a user interface, such as data templates and dockable panels, as opposed to its headless logic
- **Composition**: the registration of services in a dependency injection container; today in `NINA/Utility/IoCBindings.cs`

## Process terms

These terms describe how the work is staged:

- **Version 4 line**: `develop` from the point where 3.x moves to a release branch; interfaces may break on it until version 4 is released
- **Prework**: work that changes no behavior and happens on a feature branch before the line opens (`H0`)
- **User data**: what a user created or configured, such as profiles, settings, sequences, templates, targets and the database; it migrates, see [user-data-migration](../03-target-design/user-data-migration.md)
- **Data root**: the folder in which version 4 keeps its user data, separate from the 3.x folders
- **Migration step**: one ordered transformation of stored content from a format version to the next
- **Migration corpus**: the collection of real 3.x files that the migration tests run against
- **Settings store**: the replacement for `Properties.Settings`, see [settings-store](../03-target-design/settings-store.md)
- **Guide for plugin authors**: the document that tells plugin authors what to change, generated in part from the public API difference
- **Simulated sequence**: the integration test that connects simulator devices, runs a sequence, saves files and loads a plugin without any UI
- **Cleanup candidate**: an outdated pattern that version 4 may replace, listed in [cleanup-candidates](../03-target-design/cleanup-candidates.md)
