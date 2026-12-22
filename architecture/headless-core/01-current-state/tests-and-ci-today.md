---
title: How tests and CI are bound to Windows today
tags:
  - current-state
  - tests
  - ci
area: current-state
status: active
contentType: Reference
---

# How tests and CI are bound to Windows today

One test project holds every test, targets `net10.0-windows` and runs on a Windows runner. About 1 in 5 test files needs a WPF apartment. Nothing in CI builds or runs any NINA code on another operating system, so nothing would notice a new Windows dependency in a library.

## The test project

`NINA.Test` references every library and the application project. It has 446 C# files:

| Measure | Files |
| --- | ---: |
| All test files | 446 |
| Files that import `System.Windows` | 124 |
| Files that request a single-threaded apartment | 80 |
| Files under `Sequencer` | 179 |

The apartment requirement marks tests that construct WPF objects. The other 366 files are candidates for a headless test project, although a test can also depend on WPF indirectly through the class it tests.

`NINA.Benchmark` targets `net10.0-windows` as well and references `NINA.WPF.Base` and `NINA.Sequencer`.

## The CI workflows

The build and test workflow runs on `windows-latest` and executes 3 steps on NINA code (`.github/workflows/build-and-test.yml:21-47`):

1. Build the application project
2. Build the test project
3. Run `dotnet test` on the test project for x64

The release workflow builds the installer and packs 13 projects on Windows (`.github/workflows/build-and-release.yml:254-266`). Its Linux jobs handle publishing tasks and compile no NINA code. The test workflow has one Linux job as well, for its merge policy step (`.github/workflows/build-and-test.yml:73`).

## What is missing for a headless guarantee

Four checks do not exist today, and decision HD2 needs all of them:

- **A build without the Windows target**: no library is compiled for plain `net10.0`
- **A run on Linux**: no test executes on a Linux runner
- **A ban on Windows APIs**: no analyzer rejects a `System.Windows` reference in a headless project
- **A headless end-to-end run**: no test connects devices, runs a sequence and saves a file without the application project

The fourth check needs the service graph, which only the application project can build today (`NINA/Utility/IoCBindings.cs`, 112 registrations).

## What this means for the plan

Three conclusions shape [enforcement-and-linux-ci](../03-target-design/enforcement-and-linux-ci.md):

- **The test project has to divide** along the same line as the libraries, into a headless suite that runs on both systems and a Windows suite for views
- **The Linux job comes early**: it starts with the first platform-neutral project and grows per milestone
- **The end-to-end test shares headless composition**: revised decision HD17 in [headless-decision-log](../02-decisions/headless-decision-log.md) places a thin composition assembly (`NINA.Composition`, working name) above `NINA.Plugin`, so the application and the Linux test call the same registration method instead of keeping two lists
