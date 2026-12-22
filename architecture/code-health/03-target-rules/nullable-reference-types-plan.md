---
title: How nullable reference types are enabled across the solution
tags:
  - target-rules
  - nullable
  - code-health
area: target-rules
status: active
contentType: Conceptual
---

# How nullable reference types are enabled across the solution

Nullable reference types make the compiler check where a reference can be null. No packaged NINA library uses the feature today. Version 4 enables project-wide `<Nullable>enable</Nullable>` with `<WarningsAsErrors>Nullable</WarningsAsErrors>` in every new assembly and every headless package (`NINA.Core` through `NINA.Plugin`), converting legacy internal files too with no `#nullable disable` outside generated code. Legacy Windows-only view and shell projects (`NINA`, `NINA.WPF.Base`, `NINA.CustomControlLibrary`) stay deferred past 4.0 and are reported rather than gated. Decisions CD3 and CD27 in [code-health-decision-log](../02-decisions/code-health-decision-log.md) (revised 2026-12-21) set this scope; settings and thresholds here are proposed.

## Where the solution stands

The feature is off in every library that ships:

| Project | Source files | Setting today |
| --- | ---: | --- |
| `NINA.Core` | 262 | Off |
| `NINA.Profile` | 71 | Off |
| `NINA.Astrometry` | 57 | Off |
| `NINA.Image` | 68 | Off |
| `NINA.MGEN` | 76 | Off |
| `NINA.Equipment` | 309 | Off |
| `NINA.PlateSolving` | 27 | Off |
| `NINA.WPF.Base` | 150 | Off |
| `NINA.CustomControlLibrary` | 20 | Off |
| `NINA.Sequencer` | 304 | Off; 5 files opt in with `#nullable enable` |
| `NINA.Plugin` | 25 | Off |
| `NINA` | 194 | Off; 2 files opt in |
| `NINA.Sequencer.Generators`, `NINA.Test`, `NINA.Benchmark`, `NINA.Benchmark/StartupProbe/StartupProbe.csproj` | | On (4 of 21 project files, matching [code-health-survey-method](../01-findings/code-health-survey-method.md)) |

A text search over the libraries and the application gives the size of the work: 2,145 comparisons with null, 1,287 checks for not null, 1,744 lines with a null-conditional access and 217 `return null` statements. Each is a place where the code already knows that a value can be absent, and where an annotation records it.

## What enabling means

Enabling has 3 effects, and none changes behavior at run time:

- **Annotations**: a reference type is non-null unless written with `?`
- **Warnings**: the compiler reports a possible null dereference and a null assigned to a non-null reference
- **Metadata**: the annotations are in the compiled assembly, so a plugin that has the feature on gets warnings from NINA's contracts

The feature does not change stored files. Data contract and JSON serialization ignore the annotations, so decision HD11 on sequence files is not affected.

## The order

Projects convert bottom-up, each in the milestone in which the headless plan opens it anyway:

| When | Scope | Why then |
| --- | --- | --- |
| From the start (4.0 gate) | `NINA.PixelCore`, `NINA.Application`, `NINA.Core.WPF`, `NINA.Core.Windows`, `NINA.Sequencer.WPF`, `NINA.Composition` | New assemblies; project-wide `<Nullable>enable</Nullable>` and `<WarningsAsErrors>Nullable</WarningsAsErrors>` from creation |
| [h2-foundation-libraries](../../headless-core/04-milestones/h2-foundation-libraries.md) (4.0 gate) | `NINA.Core`, `NINA.Profile`, `NINA.Astrometry` (project-wide) | Every other project depends on their annotations |
| [h3-image-library](../../headless-core/04-milestones/h3-image-library.md) (4.0 gate) | `NINA.Image`, `NINA.MGEN` (project-wide) | Contracts are rewritten by the image pipeline plan |
| [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md) (4.0 gate) | `NINA.Equipment`, `NINA.PlateSolving` (project-wide) | Device contracts are plugin-facing |
| [h4-equipment-and-solvers](../../headless-core/04-milestones/h4-equipment-and-solvers.md) (4.0 gate) | Core plugin projects (project-wide) | Created on 3.x without the feature; converted with the move to the version 4 contracts in V34 and V35 |
| [h5-application-layer](../../headless-core/04-milestones/h5-application-layer.md) (4.0 gate) | `NINA.Application` (project-wide) | New assembly; `NINA.WPF.Base` deferred past 4.0 |
| [h6-sequencer](../../headless-core/04-milestones/h6-sequencer.md) (4.0 gate) | `NINA.Sequencer`, `NINA.Sequencer.WPF` (project-wide) | Sequence contracts are plugin-facing |
| [h7-plugin-system](../../headless-core/04-milestones/h7-plugin-system.md) (4.0 gate) | `NINA.Plugin` (project-wide) | Last in the headless chain |
| After 4.0 (reported) | `NINA`, `NINA.WPF.Base`, `NINA.CustomControlLibrary` | Legacy Windows-only view and shell projects deferred past 4.0 |

Bottom-up matters: a project that enables the feature before its dependencies sees every type from them as "unknown", and its own annotations have to be revisited later.

## How a project converts

Every new assembly and every headless package completes all 4 steps project-wide before 4.0 (legacy Windows-only view and shell projects defer conversion past 4.0):

1. Set `<Nullable>enable</Nullable>` in the project file
2. Annotate the public and plugin-facing types first, from what the code and its callers do
3. Resolve every nullable warning across all implementation files in the project, with no `#nullable disable` outside generated code
4. Set `<WarningsAsErrors>Nullable</WarningsAsErrors>` in the project file so new warnings fail the build

Step 3 is where real defects show: a warning is either a missing annotation or a path that can dereference null. Each defect found is recorded, because it is evidence for [failure-handling-findings](../01-findings/failure-handling-findings.md).

## Rules while converting

Five rules keep the annotations honest:

- **No blanket suppression**: `#nullable disable` appears only in generated code
- **The `!` operator needs a reason**: a comment says why the value cannot be null; the count per project is reported
- **Annotate what is true**: a parameter that the code checks for null is nullable; a parameter that would crash is not, and gets a guard if it is public
- **Deserialized types**: a property that a serializer fills is annotated by what a stored file can contain, not by what the constructor sets
- **Injected members**: fields filled by composition or by the container use `required` members or constructor injection where the generator and MEF allow it

## Plugin-facing contracts

An annotation on a contract is part of the contract. A plugin with the feature on gets a warning when it passes null where NINA says non-null, and can drop its own checks where NINA says a result is never null.

- **Before 4.0**: every plugin-facing interface and base class is annotated, as part of the contract review of each milestone
- **After 4.0**: correcting a wrong annotation is a small break in the sense of decision HD18; it changes warnings, never binaries
- **Plugins without the feature**: see no difference

## Checks

Three checks show progress and keep the result:

- **Per project**: `<Nullable>enable</Nullable>` and `<WarningsAsErrors>Nullable</WarningsAsErrors>` in every new assembly and every headless package, with 0 `#nullable disable` directives outside generated code
- **Solution**: a count of gated projects, of deferred legacy Windows-only view and shell projects (`NINA`, `NINA.WPF.Base`, `NINA.CustomControlLibrary`), of `!` operators and of `#nullable disable` directives, reported with the other code health numbers in [code-health-roadmap](../04-milestones/code-health-roadmap.md)
- **Guide**: the plugin template has the feature on, so new plugins see NINA's annotations

## Risks

- **Annotation by guess**: marking everything nullable silences the compiler and records nothing; the rule to annotate public types from callers is the limit
- **Volume**: about 1,200 files up to the 4.0 gate; converting with the headless milestones spreads it and avoids a second pass over moved files
- **Framework patterns**: WPF bindings, MEF imports and data contract types set members outside constructors; each pattern gets one agreed form before the first project converts
