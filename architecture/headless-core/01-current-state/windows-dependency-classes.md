---
title: Eight classes of Windows dependency and how much of each exists
tags:
  - current-state
  - dependencies
  - inventory
area: current-state
status: active
contentType: Reference
---

# Eight classes of Windows dependency and how much of each exists

A file that imports `System.Windows` can mean eight different things, and each needs a different remedy. This note defines the classes, gives the counts per project and states the remedy for each class. The per-package notes list the files.

## The eight classes

Each class has one remedy, and the remedy decides which milestone handles it:

| Class | What it is | Remedy |
| --- | --- | --- |
| A: UI-only type | Converters, validation rules, behaviors, markup extensions, XAML, windows | Move to an assembly in the Windows layer |
| B: entangled logic | Non-view code that uses a dispatcher, `Application.Current`, a brush or a bitmap | Call a seam or use a neutral type, see [ui-seams](../03-target-design/ui-seams.md) |
| C: nominal | `System.Windows.Input` for `ICommand` only | None; `ICommand` is defined in `System.ObjectModel` and exists on every platform |
| D: OS service | WMI, window messages, named kernel objects, `user32` and `kernel32` calls | A platform service with one implementation per OS, see [platform-services-and-native-libraries](../03-target-design/platform-services-and-native-libraries.md) |
| E: native library | SOFA, NOVAS, CFITSIO, LibRaw and vendor SDKs loaded by P/Invoke | A neutral loader and one binary per platform, or a Windows-only package |
| F: persisted WPF type | A WPF type whose serialized form is in a user file | A neutral type in the version 4 format and a migration step for the 3.x value, see [user-data-migration](../03-target-design/user-data-migration.md) |
| G: contract WPF type | A WPF or GDI+ type in a public signature that plugins use | A changed signature in version 4, listed in [what-changes-for-plugin-authors](../03-target-design/what-changes-for-plugin-authors.md) |
| H: Windows-only transport | COM drivers, window-message protocols, Windows-only vendor binaries | Stay Windows-only in core plugins, see [equipment-driver-packaging](../03-target-design/equipment-driver-packaging.md) |

## Files per project that import a Windows-only namespace

The first table counts files, not uses. A file appears in every column whose pattern it matches:

| Project | Files | `System.Windows` | Dispatcher or `Application.Current` | Dependency objects | `System.Drawing` | P/Invoke files | WMI |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `NINA.Core` | 262 | 127 | 14 | 21 | 1 | 4 | 2 |
| `NINA.Profile` | 71 | 4 | 1 | 0 | 0 | 0 | 0 |
| `NINA.Astrometry` | 57 | 15 | 1 | 1 | 1 | 2 | 0 |
| `NINA.Image` | 68 | 17 | 1 | 0 | 12 | 2 | 0 |
| `NINA.MGEN` | 76 | 0 | 0 | 0 | 4 | 3 | 0 |
| `NINA.Equipment` | 309 | 15 | 2 | 0 | 8 | 26 | 2 |
| `NINA.PlateSolving` | 27 | 3 | 0 | 0 | 1 | 0 | 0 |
| `NINA.Sequencer` | 304 | 107 | 20 | 33 | 2 | 0 | 0 |
| `NINA.WPF.Base` | 150 | 73 | 18 | 14 | 6 | 0 | 0 |
| `NINA.Plugin` | 25 | 1 | 1 | 0 | 0 | 0 | 0 |

`NINA.Equipment` holds 2,023 P/Invoke declarations in its 26 files. No project inside the boundary uses the registry directly.

## Calls into UI services from library code

The second table counts call sites of the static UI services that library code uses. These are the uses that the seams in [ui-seams](../03-target-design/ui-seams.md) have to keep working:

| Project | `Notification.Show*` | `MyMessageBox.Show` | `Application.Current` | `Loc.Instance[...]` | `BitmapSource` |
| --- | ---: | ---: | ---: | ---: | ---: |
| `NINA.Core` | 3 | 1 | 40 | 65 | 2 |
| `NINA.Profile` | 1 | 0 | 11 | 5 | 0 |
| `NINA.Astrometry` | 8 | 0 | 8 | 2 | 11 |
| `NINA.Image` | 5 | 0 | 1 | 10 | 46 |
| `NINA.Equipment` | 175 | 10 | 1 | 286 | 5 |
| `NINA.PlateSolving` | 9 | 0 | 0 | 25 | 2 |
| `NINA.Sequencer` | 31 | 4 | 11 | 439 | 0 |
| `NINA.WPF.Base` | 95 | 9 | 21 | 194 | 40 |
| `NINA.Plugin` | 1 | 0 | 1 | 6 | 0 |

Two readings follow from the table:

- **Notifications are the widest dependency**: 328 call sites inside the boundary reach a toast window in `NINA.Core`
- **Localization is not a Windows dependency**: `Loc.Instance` reads embedded resources; only the `LocExtension` binding class in the same file is WPF (`NINA.Core/Locale/Loc.cs:57`)

## How the classes distribute

The classes are not spread evenly, which shapes the milestone order in [headless-roadmap](../04-milestones/headless-roadmap.md):

- **`NINA.Core`**: mostly class A. 94 of its 127 WPF files are converters and validation rules
- **`NINA.Profile` and `NINA.Astrometry`**: classes B, F and G in a small number of files
- **`NINA.Image`**: class G, handled by the image pipeline plan
- **`NINA.Equipment`**: classes E and H dominate; WPF use is limited to 15 files
- **`NINA.Sequencer`**: 65 class A files next to the engine, and class G on the entity base types
- **`NINA.WPF.Base`**: logic and views in one assembly; the split is the work
- **`NINA.Plugin`**: one class B site and one class D site in the loader

## Search patterns behind the counts

The counts come from regular-expression searches over `*.cs` files outside `bin` and `obj`:

- **`System.Windows`**: a `using System.Windows` directive, with or without a sub-namespace
- **Dispatcher or `Application.Current`**: the word `Dispatcher` or the text `Application.Current`
- **Dependency objects**: `DependencyProperty`, `DependencyObject`, `FrameworkElement` or `UIElement`
- **P/Invoke**: a `DllImport` or `LibraryImport` attribute
- **WMI**: `System.Management` or `ManagementObjectSearcher`
- **Call sites**: the literal method or indexer text in the column heading

`H0` turns these searches into a checked-in report, so that every later milestone can show its count going down.
