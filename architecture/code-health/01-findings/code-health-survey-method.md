---
title: How the code health survey was done
tags:
  - findings
  - method
  - code-health
area: findings
status: active
contentType: Reference
---

# How the code health survey was done

The survey is a static reading of the source on 2026-12-20. Four passes read the code for one subject each: async and threading, failure handling, historical code and optimization candidates. Nothing was built, run or measured. The lines behind the findings with the largest effect were read a second time, and 3 claims of the first reading were corrected. This page states the scope, the search patterns behind the counts and the limits, so that a later survey can repeat the numbers.

## Scope

The survey covers tracked files of 12 shipping projects at commit `d85f0ca44`:

- **In scope**: `NINA.Core`, `NINA.Profile`, `NINA.Astrometry`, `NINA.Image`, `NINA.MGEN`, `NINA.Equipment`, `NINA.PlateSolving`, `NINA.Sequencer`, `NINA.WPF.Base`, `NINA.CustomControlLibrary`, `NINA.Plugin` and `NINA` (matching the project table in [nullable-reference-types-plan](../03-target-rules/nullable-reference-types-plan.md); the original 10-project text searches covered 1,467 source files before adding `NINA.MGEN` and `NINA.CustomControlLibrary`)
- **Excluded**: build output, generated files, `NINA.Test`, `NINA.Benchmark` and the Accord imaging fork
- **Vendor SDK files**: under `NINA.Equipment/SDK`; included only where a count says so
- **Not surveyed again**: the image pipeline and the Windows dependencies, which have their own plans

The working folder contains directories of other branches that hold build output and no source. They are not tracked and were not counted.

## Search patterns

Counts are matches of a regular expression per line unless stated:

| Count | Pattern | Remark |
| --- | --- | --- |
| Blocking on a task | `\.Result\b`, `\.Wait\(`, `GetAwaiter\(\)\.GetResult\(\)` | About 47 matches; about 30 are blocking after reading |
| `async void` | `async void ` | 13, plus 10 lambdas found by reading |
| Discarded task | `_ =` at the start of a statement | 147 lines; about 58 discard a task |
| `Task.Run` | `Task\.Run\(` | 226 in 100 files |
| `Thread.Sleep` | `Thread\.Sleep\(` | 12 |
| Lock statements | `\block\s*\(` | 348 to 351 depending on the scope |
| Empty `catch` | `catch\s*(\([^)]*\))?\s*\{\s*\}` across lines | 217 in 99 files; 140 to 144 on one line |
| Notifications in libraries | `Notification\.Show(Error\|Warning\|ExternalError)\(` | 302 in the 9 libraries |
| Obsolete members | `\[Obsolete` | 103 outside vendor SDK files and tests; 413 with them |
| Property change calls | `RaisePropertyChanged\(` | 2,193 in 295 files |
| Eager log formatting | `Logger\.(Trace\|Debug)\(\$"` | 446 |
| Nullable context | `<Nullable>` in project files, `#nullable enable` in source | 4 of 21 project files; 7 source files |
| Null handling | `== null\|is null`, `!= null\|is not null`, `\?\.`, `return null;` | 2,145, 1,287, 1,744 and 217 |

Two passes can differ by a few matches because their scopes differ; the notes cite the number of the pass that read the code.

## How a finding was confirmed

Each finding has one of 3 levels, and the findings notes say which:

- **Read once**: one pass read the code around the match
- **Read twice**: the cited lines were opened again after the pass reported
- **Candidate**: a pattern match or a structural observation that needs a measurement or a second reading

All optimization entries are candidates by definition.

## Corrections after the second reading

The second reading changed 3 claims, which shows the error rate of one pass:

- **Hung instruction**: the first reading said the engine marks an instruction as finished after the 2 minute limit. The code throws a cancellation at `SequenceItem.cs:269`; the instruction is not marked finished, and its task is still orphaned
- **`BaseINPC`**: the first reading said the base class is marked obsolete. The attribute at `BaseINPC.cs:60` is on `SerializableINPC`
- **Line numbers in `DeviceUpdateTimer.cs`**: `Stop` is at `:74-79` and `Run` at `:89-93`

One claim of a pass was dropped: that no `PeriodicTimer` is used. `DeviceUpdateTimer.cs:95` and `Sequence2VM.cs:288` use one.

## Limits

Five limits apply to every number in this plan:

- **No runtime evidence**: how frequently a path fails or how long it takes is unknown
- **Sampling**: about 25 of the sequence instructions and the ASCOM device and telescope wrappers were read; most vendor drivers and the parallel and conditional strategies were not
- **Plugins**: no plugin source was read, so plugin behavior and plugin use of a type are unknown
- **Text search**: a regular expression does not understand C#; a count can include a comment or miss a multi-line form
- **Package status**: taken from memory, not from the package source

## Repeating the survey

The counts are meant to fall. [code-health-roadmap](../04-milestones/code-health-roadmap.md) reports them per milestone, and the analyzers in [async-and-threading-rules](../03-target-rules/async-and-threading-rules.md) and [failure-handling-rules](../03-target-rules/failure-handling-rules.md) replace the text searches once a project has converted.
