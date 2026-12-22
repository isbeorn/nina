---
title: How headless code reaches the user interface without knowing it
tags:
  - target-design
  - seams
  - mvvm
area: target-design
status: active
contentType: Conceptual
---

# How headless code reaches the user interface without knowing it

Headless code needs 8 things from a user interface today: the UI thread, notifications, prompts, dialogs, file and folder dialogs, icons, filtered list views and localized XAML text. Each becomes a seam: a neutral contract in `NINA.Core` that the host fills. Every seam has a default that works without a UI, so a test or a headless host needs no setup. Interface and member names in this note are proposed.

## Rules for every seam

Four rules apply to each seam:

- **Neutral signature**: base class library types and NINA types only
- **Host-provided**: the WPF application registers the WPF implementation at composition
- **Working default**: without a host implementation, the seam does something defined, not nothing
- **No static access to WPF**: `Application.Current` and `Dispatcher` do not appear in a headless assembly

## UI thread

Headless code reaches for the UI thread through static access today: `Application.Current` appears 94 times inside the boundary, and 58 files use it or a dispatcher, see [windows-dependency-classes](../01-current-state/windows-dependency-classes.md). The seam is a dispatcher contract:

```csharp
public interface IUiDispatcher {
    bool CheckAccess();
    void Post(Action action);
    Task InvokeAsync(Action action);
    Task InvokeAsync(Func<Task> action);
    Task<T> InvokeAsync<T>(Func<T> function);
}
```

The WPF implementation wraps the application dispatcher. The headless default runs actions one after the other on a queue of its own; a call from inside that queue runs at once, so nested calls do not deadlock. An async lambda needs the `Func<Task>` overload, because as an `Action` it becomes `async void`. `AsyncObservableCollection` and `ObservableLimitedSizeStack` take the dispatcher from the seam instead of building a `DispatcherSynchronizationContext` (`NINA.Core/Utility/AsyncObservableCollection.cs:28-30`).

`IUiDispatcher` exists strictly for UI-thread marshaling and is never a synchronization mutex. The queue keeps the order that WPF gives today, but code that changes state outside the dispatcher is still concurrent, so headless view models and observable collections must guard concurrent mutations explicitly and be tested under concurrent background mutations in the headless test suite.

A call site should question whether it needs the UI thread at all. A view model that raises change notifications from a worker thread is a WPF concern, and the binding layer can marshal it.

## Notifications

Library code shows a notification at 328 places through the static `Notification` class, which owns a WPF window. The static entry point stays, like `Logger`, and forwards to a sink:

- **WPF sink**: the existing toast window, in `NINA.Core.WPF`
- **Default sink**: writes the message to the log with its severity

## Prompts

A prompt stops code until a person answers. `MyMessageBox.Show` does that with WPF result enums, at 24 places inside the boundary. The seam is asynchronous and makes the unattended answer explicit:

```csharp
public interface IUserPrompt {
    Task<PromptResult> AskAsync(
        PromptRequest request, CancellationToken token);
}
```

A `PromptRequest` contains text, the allowed answers and the answer to use when nobody is there. The default implementation returns that answer and logs the question. A sequence that runs unattended therefore never waits for a click.

## Dialogs and setup views

`IWindowService` opens a window for a view model and takes WPF enums as options (`NINA.Core/Utility/WindowService/WindowService.cs:39`). Nineteen device classes use it for setup dialogs, and operational features such as plate-solving status and meridian flip progress also present status view models through it.

The headless contract separates two kinds of requests and drops the WPF enums:

- **Interactive setup dialogs** (such as device `SetupDialog()`): require a human operator and have no unattended meaning. The WPF implementation opens the view through a data template; the headless default fails the request with a clear error naming the device
- **Operational status and progress views** (such as plate-solving or centering status and meridian flip progress): backed by typed headless view models and mediator events. The WPF implementation opens the status view; the headless default treats presentation as an optional no-op and logs status updates, so unattended sequences with centering or meridian flips run on Linux without a UI host

## File and folder dialogs

`CoreUtil.GetFilteredFileDialog` (`NINA.Core/Utility/CoreUtil.cs:300`), `FileCamera`, `H5` view models and 3 sequencer items (`NINA.Sequencer/SequenceItem/Utility/ExternalScript.cs:47`, `LoadImagingLayout.cs:73` and `SaveSequence.cs:67`) open `Microsoft.Win32.OpenFileDialog` or `SaveFileDialog` directly. A neutral file and folder dialog seam in `NINA.Core` replaces these calls in milestone `H2` rather than waiting for `H5`.

- **WPF implementation**: wraps the Windows file and folder dialogs in `NINA.Core.WPF`
- **Default implementation**: returns cancelled or throws a clear error for interactive selection in a headless run, so unattended callers never block on a missing picker

## Icons and resources

Entities and dockable panels expose a WPF geometry today. By decision HD15 they expose neutral path data instead, and `IApplicationResourceDictionary` leaves the headless contracts. A WPF converter in the Windows layer builds a geometry from the data at binding time. [neutral-value-types](neutral-value-types.md) defines the type and [headless-sequencer](headless-sequencer.md) the entity side.

## Filtered list views

Four sequencer controllers and the sequencer factory expose `ICollectionView`, a type from a WPF assembly. In version 4 they expose the collection, the filter text and the grouping key as plain properties. The view builds its collection view from them.

## Localized text in XAML

`Loc.Instance` reads embedded resources and stays in `NINA.Core`. The `LocExtension` binding class moves to `NINA.Core.WPF`. Plugin XAML that uses it changes the assembly name in its namespace declaration, see [what-changes-for-plugin-authors](what-changes-for-plugin-authors.md).

## What the seams do not cover

Three areas are not seams:

- **Commands**: per decision CD10 and the owner's 2026-12-21 decision, NINA's `RelayCommand` and `AsyncCommand` are removed in favor of `CommunityToolkit.Mvvm` with explicit `[NotifyCanExecuteChangedFor]` and `NotifyCanExecuteChanged()` wiring and explicit command error handling. There is no wrapper shim and no neutral `CommandManager.RequerySuggested` refresh seam. `RelayCommandExtensions.RegisterPropertyChangeNotification` (`NINA.Core/Utility/AsyncCommand.cs:116`) migrates off `Application.Current.Dispatcher` or is replaced by explicit notifications
- **Value types**: colors, points, vectors and images get neutral types, see [neutral-value-types](neutral-value-types.md)
- **Operating-system services**: serial port discovery, USB watching and file unblocking get platform services, see [platform-services-and-native-libraries](platform-services-and-native-libraries.md)
