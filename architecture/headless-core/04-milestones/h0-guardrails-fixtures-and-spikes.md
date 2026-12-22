---
title: "H0: guardrails, fixtures and spikes before the version 4 line opens"
tags:
  - milestones
  - h0
  - preparation
area: milestones
status: active
contentType: How-to
---

# H0: guardrails, fixtures and spikes before the version 4 line opens

H0 prepares the version 4 line without restructuring NINA. It produces the measurements, test data and answers that the later milestones depend on. It runs on a feature branch while `develop` is still 3.x, and its results merge into 3.x. Two of them change product code there: unknown entities keep their content (P24), and the UI smoke suite adds a start option and automation identifiers (P23). Its work items, with the checks that complete each one, are tracked in [h0-work-items](../../work-items/h0/h0-work-items.md).

## Goal

Know the starting point in numbers, have real 3.x data to test migration with, and settle every "does this work on Linux" question that could change the design.

## Entry criteria

None. H0 can start at once.

## Deliverables

Nine deliverables:

- **Dependency report**: a script that counts Windows dependencies per project with the patterns from [windows-dependency-classes](../01-current-state/windows-dependency-classes.md), and a CI step that publishes the result
- **Public API baseline**: the public surface of each 3.x package as generated text files, the input for the later difference in [what-changes-for-plugin-authors](../03-target-design/what-changes-for-plugin-authors.md)
- **Migration corpus**: 3.x profiles, dock layouts, settings files, databases, sequences, templates and targets with personal values removed, as described in [user-data-migration](../03-target-design/user-data-migration.md)
- **Linux spikes**: one small test program per open question, run on a Linux runner
- **Native builds**: SOFA and NOVAS built for `linux-x64`, with architecture-parameterized build scripts ready for `arm64` (decision HD30)
- **Baseline of the XAML surface**: the resource keys, view slots and controls that plugins may use, each control with its assembly (decision HD22), see [plugin-ui-contributions](../03-target-design/plugin-ui-contributions.md)
- **Usage scan of published plugins**: the scan of [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md) as a tool of the repository, joined with the API difference
- **UI smoke suite**: a test project that drives the running WPF application with FlaUI and the built-in simulators, started on 3.3, see [ui-smoke-tests](../03-target-design/ui-smoke-tests.md)
- **Unknown entities keep their content**: the change to 3.x that lets both versions share sequence files, see [unknown-entity-preservation](../03-target-design/unknown-entity-preservation.md)

## The Linux spikes

Each spike answers one question with a yes or a no and names the fallback:

| Question | If the answer is no |
| --- | --- |
| Does `Microsoft.Data.Sqlite` run the 15 migration scripts and catalog queries on Linux (decision HD29)? | Fix the SQL script or query incompatibility found by the test |
| Does MEF compose exports from a loaded assembly on Linux? | Not expected; it would force a new discovery mechanism |
| Do the ASCOM Alpaca client packages connect to a simulator on Linux? | Write the Alpaca client calls against the HTTP interface directly |
| Do the Alpaca simulators run on the CI runner? | Use an in-process fake behind the Alpaca client |
| Does `System.IO.Ports` open a port on Linux? | Serial devices stay in the Windows package for now |
| Do the CFITSIO and LibRaw native libraries load through `NativeLibrary` using `External/<rid>/<folder>` (decision HD30)? | Build them with the same parameterized scripts as SOFA and NOVAS |
| Does the settings import rule select the right `user.config` on real machines? | Refine the rule, or ask the user at first start |

## Exit gates

H0 is done when 7 things hold:

- **The report runs in CI** and its numbers match the tables in this vault, or the tables are corrected
- **The API baseline exists** for all 13 packaged projects
- **The corpus has files from at least 3 different installations**, including one with a long upgrade history and one with plugin content
- **Every spike has a recorded answer** in [headless-open-questions](../05-open-items/headless-open-questions.md)
- **SOFA and NOVAS reference tests pass on Linux** against the existing expected values in `NINA.Test/AstrometryTest`
- **The UI smoke suite runs in CI** on the 3.x line, and its first 6 flows pass
- **A sequence with plugin entities keeps its content** when 3.x loads and saves it without the plugin

## Risks

- **The corpus is too small**: migration then passes in tests and fails on real installations; mitigated by asking nightly testers for files early
- **A spike fails late**: every spike is in H0 for this reason
