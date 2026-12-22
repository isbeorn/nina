---
title: Which outdated patterns version 4 can clean up
tags:
  - target-design
  - cleanup
  - version-4
area: target-design
status: active
contentType: Reference
---

# Which outdated patterns version 4 can clean up

Version 4 may replace outdated patterns instead of wrapping them (decision HD6 in [headless-decision-log](../02-decisions/headless-decision-log.md)). This note is the working list for the libraries inside the headless boundary. It contains what the dependency analysis found. Patterns that an analysis of Windows dependencies does not show, such as async use, failure handling and historical code, are surveyed in the code health plan, which starts at [00-Code-Health-Index](../../code-health/00-Code-Health-Index.md). A candidate enters a milestone only with a stated reason and a migration step where user data is affected.

## How to read the list

Each candidate has one of 4 states:

- **Decided**: the owner decided it
- **In the design**: the target design of this vault depends on it
- **Proposed**: recommended, not required for the headless goal
- **Question**: needs the owner's view before any work

## Candidates required by the headless goal

These candidates are part of the target design, because the pattern itself is the Windows dependency:

| Pattern today | Replacement | State |
| --- | --- | --- |
| `Properties.Settings` in host and plugins | [settings-store](settings-store.md) | Decided, HD9 |
| Entity and panel icons as WPF geometry | Neutral vector path data | Decided, HD15 |
| Vendor drivers inside `NINA.Equipment`, created by name in choosers | Core plugins with device providers, [equipment-driver-packaging](equipment-driver-packaging.md) | Decided, HD16 |
| Static access to `Application.Current` and the dispatcher | Dispatcher seam, [ui-seams](ui-seams.md) | In the design |
| Static `Notification` with its own window | Static entry point with a sink | In the design |
| Blocking message boxes with WPF enums | Asynchronous prompt with an unattended answer | In the design |
| Commands bound to `CommandManager` | Removed in favor of `CommunityToolkit.Mvvm` with explicit `[NotifyCanExecuteChangedFor]` and `NotifyCanExecuteChanged()` wiring; no neutral command classes kept | Decided, CD10 |
| WPF values in contracts and profiles | [neutral-value-types](neutral-value-types.md) | In the design |
| Three copies of a `kernel32` library loader | One loader on `NativeLibrary` | In the design |
| Static path fields such as `CoreUtil.APPLICATIONTEMPPATH` | Path service | In the design |
| `ICollectionView` on factories and controllers | Collections and filter properties | In the design |
| Service registration only in the executable | Thin headless registration extension in `NINA.Composition` (working name) above `NINA.Plugin` | Decided, HD17 |
| Entity Framework 6 with `System.Data.SQLite` | `Microsoft.Data.Sqlite` with direct SQL migrations | Decided, HD29 |
| Remaining 32-bit `x86` logic: `DllLoader.IsX86`, `ImageSaveMediatorX86`, `x86` folders | Removed while keeping portable RID resolution ready for `arm64` | Decided, HD30 |

## Candidates that the freedom of version 4 allows

These are not needed to run on Linux. They become cheap in a release that already migrates data and rebuilds every plugin:

| Pattern today | Possible replacement | What it costs | State |
| --- | --- | --- | --- |
| Handwritten observable property boilerplate | `CommunityToolkit.Mvvm` `[ObservableProperty]` generators (handwritten commands are already removed by CD10) | Mechanical edits per touched class | Proposed, per touched class |
| Unused native FreeImage binary (`NINA/External/x64/FreeImage`) | Removed once image pipeline and `Magick.NET-Q16` (HD31) cover all formats | None | Proposed |
| MEF version 1 for plugin discovery | A discovery mechanism without attribute-based composition | Every plugin export changes | Question |
| Cygwin-based local plate solver | Direct call of the solver program | Windows users of that solver need a different setup | Question |
| Per-vendor conditional compilation for Linux in SDK wrappers | The neutral loader's name mapping | None | Proposed |

## Candidates the owner ruled out

Two candidates from the analysis are closed by decision:

- **A new sequence file format**: stable entity identifiers instead of CLR type names would break the compatibility with 3.x that decision HD11 requires; the format stays
- **A new profile format**: version 4 keeps the data contract XML format of 3.x (decision HD34)

## Candidates from the image pipeline

The image pipeline vault owns its own list: the forced collection after each frame, the `Accord.Imaging` fork, rendered-bitmap contracts and the NINA v1 detector. They are not repeated here.

## Rules for taking a candidate

Freedom to break is not a reason to change. A candidate is taken when 3 conditions hold:

- **A named problem**: the note that proposes the change states what is wrong today, with evidence
- **A migration answer**: if stored data changes, the step exists in [user-data-migration](user-data-migration.md) and the corpus covers it
- **A guide entry**: if a plugin has to change, [what-changes-for-plugin-authors](what-changes-for-plugin-authors.md) says how

A candidate without all three waits. This keeps the long-running line from growing without limit, which is risk HR2 in [headless-risks](../05-open-items/headless-risks.md).

After 4.0, decision HD18 narrows the window: a small break in a minor version is possible where a gap is found, and a pattern-wide replacement in a plugin-facing contract waits for the next major version.

## What the owner can add

The list covers what a search for Windows dependencies exposes. It did not evaluate mediator registration or profile change handling. View-model base classes (decision CD10) and the device lifecycle ([device-model](device-model.md)) are settled in the code health plan. If the owner names further patterns, each becomes a row with the same 3 conditions.
