---
title: How the build keeps headless packages headless
tags:
  - target-design
  - ci
  - enforcement
area: target-design
status: active
contentType: Conceptual
---

# How the build keeps headless packages headless

A headless package stays headless only if the build refuses the alternative. Four mechanisms do that: the target framework, analyzers, a test suite that runs on Linux and one simulated sequence that exercises the packages end to end. Each is added when the first project needs it and applies to every project converted after that. Tool and project names in this note are proposed.

## Target framework

A project that targets `net10.0` without `UseWPF` cannot compile a WPF type, and it cannot reference a project that targets `net10.0-windows`. This is the main guard and needs no tooling.

It does not catch 2 things: Windows-only APIs that exist in the neutral class library, and P/Invoke declarations for Windows libraries.

## Analyzers

Three analyzer rules close the gap in headless projects:

- **Platform compatibility**: the SDK's platform analyzer (CA1416) reports calls to APIs marked as Windows-only, such as the registry or named wait handles; it is an error in headless projects
- **Banned symbols**: a banned-API list rejects `System.Management`, `Microsoft.Win32`, `System.Drawing` and P/Invoke declarations for `kernel32`, `user32` and `advapi32`
- **Reference check**: an architecture test loads each headless assembly and fails if it references a Windows-layer assembly or a WPF framework assembly

Code that is Windows-only by nature lives in the Windows layer, not behind a runtime check in a headless project.

## Test projects

The single test project divides along the same line as the libraries, see [tests-and-ci-today](../01-current-state/tests-and-ci-today.md):

| Project | Target | Runs on | Content |
| --- | --- | --- | --- |
| `NINA.Test.Headless` (working name) | `net10.0` | Windows and Linux | Logic, engine, serialization, migration, drivers with simulators |
| `NINA.Test` | `net10.0-windows` | Windows | Views, templates, WPF seam implementations, Windows drivers |

A test moves to the headless project together with the class it tests. A test that needs a single-threaded apartment stays in the Windows project by definition.

A third kind of test drives the running WPF application through its user interface. [ui-smoke-tests](ui-smoke-tests.md) describes that suite, which starts as prework on 3.3.

## Jobs in CI

The build and test workflow gets a second job. Both jobs run on every pull request to the version 4 line:

| Job | Runner | Steps |
| --- | --- | --- |
| Windows | `windows-latest` | Build the application, run both test projects |
| Linux | `ubuntu-latest` | Build the headless projects, run the headless tests, run the simulated sequence |

The Linux job needs the `linux-x64` native libraries from [platform-services-and-native-libraries](platform-services-and-native-libraries.md). It uses no display server.

## The simulated sequence

One integration test proves decision HD2. It calls the thin headless registration extension in `NINA.Composition` above `NINA.Plugin` (`AddNinaHeadlessServices`, working name; decision HD17 in [headless-decision-log](../02-decisions/headless-decision-log.md)) with default seams and runs these steps:

1. Create a data root in a temporary folder and a profile in it
2. Load a test plugin that contributes one sequence instruction
3. Connect a simulator camera, and a mount, focuser and filter wheel served by Alpaca simulators
4. Load a stored sequence that slews, focuses, takes exposures and runs the plugin's instruction
5. Run the sequence to its end
6. Assert that the image files exist, that their headers hold the expected values and that no prompt waited for an answer

The variant with failures (V59) covers a whole night and runs on the accelerated clock of [replaceable-clock](replaceable-clock.md). The test grows with the milestones: device connection after [h4-equipment-and-solvers](../04-milestones/h4-equipment-and-solvers.md), the sequence after [h6-sequencer](../04-milestones/h6-sequencer.md) and the plugin after [h7-plugin-system](../04-milestones/h7-plugin-system.md). Whether the ASCOM project's Alpaca simulators run on the Linux runner is checked in [h0-guardrails-fixtures-and-spikes](../04-milestones/h0-guardrails-fixtures-and-spikes.md).

## Checks for the decisions on files and contracts

Two further checks protect what the owner decided beyond the headless goal:

- **Sequence file round trip**: every corpus sequence, template and target is saved by version 4 and loaded by a 3.x build on the Windows job; the entity trees must match (decision HD11)
- **Public API baseline**: from the 4.0 release on, the public surface of each package is compared with a stored baseline; a removed or changed member has to update the baseline in the same change, so every break is visible in review and can be named in the release notes (decision HD18)

## The dependency report

A script counts Windows dependencies per project with the search patterns from [windows-dependency-classes](../01-current-state/windows-dependency-classes.md). It serves 2 purposes:

- **Progress**: the counts per project fall with each milestone and reach 0 for a project when it converts
- **Regression**: for a project that is not converted yet, the count may not rise

The script produces the numbers this vault reports, so later readings are comparable.

## Differences that only show at run time

Some differences between systems pass every compile-time check. The headless tests cover them directly:

- **Case-sensitive file names**: resources, plugin folders and file extensions
- **Path separators**: stored paths from 3.x contain backslashes and are normalized in migration
- **Culture and line endings**: number formats in file headers and text files
- **Missing native library**: fails with the tried path, not with a silent fallback
- **Concurrent background mutations**: headless view models and observable collections (`AsyncObservableCollection`, `ObservableLimitedSizeStack`) behave safely under concurrent mutations with the queued `IUiDispatcher` default, see [ui-seams](ui-seams.md)
