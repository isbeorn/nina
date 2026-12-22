---
title: "C5-04: One MVVM stack"
tags:
  - work-item
  - c5
area: work-items
status: active
contentType: Reference
---

# C5-04: One MVVM stack

Work item of workstream `C5` in [c5-work-items](c5-work-items.md), executed in stage 1 before files move between assemblies. Roadmap entry V05 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The MVVM Light copy (`GalaSoft`) and NINA's handwritten `RelayCommand` and `AsyncCommand` are removed in favor of `CommunityToolkit.Mvvm` with explicit `[NotifyCanExecuteChangedFor]`/`NotifyCanExecuteChanged()` wiring and explicit command error handling; `RelayCommandExtensions.RegisterPropertyChangeNotification` is removed or moved off `Application.Current.Dispatcher`; `BaseINPC` stays as a thin wrapper over `ObservableObject` and `SerializableINPC` stays for the 7 data-contract types with its `[Obsolete]` attribute removed (revised decision CD10)

## Complete when

1. A search finds no file that uses `GalaSoft`
2. A search finds no NINA-owned `RelayCommand` and no NINA-owned `AsyncCommand`
3. `BaseINPC` derives from `ObservableObject`, and the WPF tests that instantiate views and property notifications pass

## Does not count as complete

- `GalaSoft` or a NINA-owned command wrapper kept as a shim
- A notification lost where a command or property changed

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
3. none
