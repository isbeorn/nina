---
title: What is not decided or not verified in the headless core plan
tags:
  - open-items
  - questions
area: open-items
status: active
contentType: Reference
---

# What is not decided or not verified in the headless core plan

The owner answered every proposal of this plan on 2026-12-20, and [headless-decision-log](../02-decisions/headless-decision-log.md) records the answers. What remains are details that the decisions opened, technical choices that belong to a milestone, expectations that no test has confirmed and inferences from reading code. This note separates them, so that nothing unverified reads as settled.

## Details opened by the decisions

Points that only the owner can decide are collected on one page, [proposals-for-the-owner](../../proposals-for-the-owner.md). The rest is settled in the work.

Five details follow from decisions and need an answer during the named work. The owner settled core plugin disable and failure rules in HD21, vendor views moving to core plugins under device slots in HD28 and the thin composition assembly above `NINA.Plugin` (`NINA.Composition`, working name) in revised HD17.

| Detail | From | Needed for |
| --- | --- | --- |
| Where is the disabled state of a core plugin stored, in 3.x and in version 4? | HD21 | [core-driver-plugins-in-3x](../04-milestones/core-driver-plugins-in-3x.md) |
| Which driver families share one core plugin? | HD16 | [core-driver-plugins-in-3x](../04-milestones/core-driver-plugins-in-3x.md) |
| Are PinPoint and the Cygwin-based solver core plugins too? | HD16 | [h4-equipment-and-solvers](../04-milestones/h4-equipment-and-solvers.md) |
| The neutral icon type: one path or several, with which fill rule and view box | HD15 | [h2-foundation-libraries](../04-milestones/h2-foundation-libraries.md) |
| The final name of `NINA.Core.Windows` and `NINA.Composition` | HD14, HD17 | [h2-foundation-libraries](../04-milestones/h2-foundation-libraries.md), [h7-plugin-system](../04-milestones/h7-plugin-system.md) |

## Technical choices still open

One technical choice is left to the milestone that needs it (compressed image and TIFF I/O is decided as `Magick.NET-Q16` in HD31, and the database provider is decided as `Microsoft.Data.Sqlite` in HD29):

- **Plugin discovery**: MEF stays in this plan; a replacement is a cleanup question

Three details of plugin views are still proposed in [plugin-ui-contributions](../03-target-design/plugin-ui-contributions.md), after decisions HD22 to HD28: one resolver for template lookups, the name of the platform attribute of a UI assembly, and the form of the baseline file for the XAML surface. The Windows-layer assembly of each of the 99 NINA types that plugin XAML names has to be chosen before 4.0 (decision HD23).

## Further patterns to clean up

[cleanup-candidates](../03-target-design/cleanup-candidates.md) lists what a search for Windows dependencies exposes. The owner asked for a survey of further outdated patterns on 2026-12-20; the code health plan holds it, and its proposals are in [code-health-open-questions](../../code-health/05-open-items/code-health-open-questions.md). A change to a plugin-facing contract belongs before the 4.0 release (decision HD18).

## Not verified yet

These statements are expectations. The spikes in [h0-guardrails-fixtures-and-spikes](../04-milestones/h0-guardrails-fixtures-and-spikes.md) test each one:

- **`Microsoft.Data.Sqlite` runs the 15 migration scripts and catalog queries on Linux (HD29)**
- **MEF composition works on Linux**
- **The ASCOM Alpaca client packages work on Linux without a Windows dependency**
- **The ASCOM Alpaca simulators run on a Linux CI runner**
- **`System.IO.Ports` opens serial ports on Linux for the devices NINA supports**
- **CFITSIO and LibRaw load through `NativeLibrary` with the `External/<rid>/<folder>` layout (HD30)**
- **The rule for selecting the 3.x `user.config` picks the file a user expects**
- **A file saved by version 4 opens in a 3.x build**: depends on how the 3.x reader treats unknown properties and types in every position of the file

## Inferences from reading code

These statements come from reading code and searching text, not from running it:

- **File counts per dependency class**: produced by text patterns; a file can be counted in the wrong class, and an indirect dependency through a base class is not counted
- **About 100 logic files in `NINA.WPF.Base`**: classified by folder and imports, not file by file
- **Plugin settings in the host's `user.config`**: observed in one file on one machine, where 21 sections exist; the mechanism is the default of the .NET settings provider
- **Sequential plugin loading is caused in part by the settings mechanism**: stated by the owner; the loader's loop is sequential (`NINA.Plugin/PluginLoader.cs:332`), and the code does not say why
- **The 366 test files without an apartment requirement can move to the headless suite**: an upper bound; a test can need WPF through the class it tests
- **Every icon geometry converts to path data without loss**: the 172 resources were counted, not inspected; a geometry that uses transforms or combined geometries needs flattening

## Measurements that do not exist

Four numbers would sharpen the plan and have not been taken:

- **Time and size of a first-start migration** for a large installation
- **Number of public members that change**, per package; the API difference in H0 produces it
- **Number of published plugins that use each changed member**: measured for the members known today in [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md); 4 plugins reference a vendor driver class, 70 use a member with a WPF, GDI+ or Accord type in its signature, and 116 reference `NINA.WPF.Base`. The count per changed member needs the API difference of milestone H0 as its second input; XAML key, slot and control usage across the 127 published plugins is already measured in [plugin-ui-contributions](../03-target-design/plugin-ui-contributions.md)
- **Start-up time with every driver as a core plugin**

## Outside the plan

Four topics were set aside by decision, not forgotten:

- **A headless host and a cross-platform UI**: decision HD4
- **Real equipment on Linux or macOS**: decision HD2
- **macOS as a CI target**: Linux is the proof; nothing in the design is specific to Linux
- **ARM processors in CI**: CI builds and gates on `linux-x64` only (HD2), while native resolution (`External/<rid>/<folder>`) and build scripts are parameterized for `arm64` readiness (HD30)
