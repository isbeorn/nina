---
title: "H8: the headless gates for a stable version 4"
tags:
  - milestones
  - h8
  - release
area: milestones
status: active
contentType: How-to
---

# H8: the headless gates for a stable version 4

H8 is not a block of new work. It is the list of conditions the headless side must meet before version 4 is released as stable, and the time in which nightly testers and plugin authors find what the earlier milestones missed. The image pipeline plan has its own release gates; [version-4-strategy](../../version-4-strategy.md) lists both. Its work items, with the checks that complete each one, are tracked in [h8-work-items](../../work-items/h8/h8-work-items.md).

## Goal

Version 4 ships with a headless core that is proven on Linux, with user data that migrates cleanly and with a complete guide for plugin authors.

## Entry criteria

One criterion: H7 is done.

## Deliverables

Five deliverables:

- **Migration hardening**: the corpus is extended with files from nightly testers, and every reported migration failure becomes a corpus file
- **Hardware pass on Windows**: testers confirm each vendor driver family from its core plugin
- **Documentation**: the user-facing documentation in `NINA.Docs` describes the upgrade from 3.x, the way back, the migration and the plugin reinstall
- **Repository documents**: `ARCHITECTURE.md` and the per-project architecture documents describe the version 4 layout
- **Package publication**: the release workflow packs the new set of packages

## Exit gates

Version 4 passes the headless gates when 8 things hold:

- **Headless**: no assembly inside the boundary has a Windows target, and the analyzers report no exception
- **Linux**: the headless suite and the simulated sequence pass on the Linux job for the release commit
- **Migration**: the full corpus passes, and no open migration failure is reported
- **3.x untouched and files shared**: the upgrade test with the way back to 3.x and the sequence file round trip pass
- **Windows parity**: the WPF application passes the Windows suite, and the device list matches 3.x on the test machines
- **Plugin authors**: the guide is complete and the public API baseline is recorded; no number of ported plugins is required (decision HD20)
- **No transition code**: no adapter or fallback for a 3.x contract exists in the headless packages
- **Code health**: the 5 gates of revised decision CD27 hold (project-wide nullable reference types with warnings as errors in every new assembly and every headless package per decision CD3, pinned threading analyzer errors inside the headless boundary per CD15, MVVM Light and own command classes removed with thin `BaseINPC` retained per CD10, optimization decisions recorded and the simulated night reporting every injected failure), see [code-health-roadmap](../../code-health/04-milestones/code-health-roadmap.md)

## Risks

- **Users cannot move without their plugins**: no plugin gate exists by decision HD20; a release user gets 4.0 through the normal update (HD37). The release notes in the update window name the plugin change, a user can wait by not accepting the update, and the untouched 3.x data allows a return
- **A long tail of migration reports**: every report is cheap to fix while the corpus mechanism exists; the risk is in files nobody sent
- **Pressure to release before the gates hold**: the gates are the definition of done from decision HD2 in [headless-decision-log](../02-decisions/headless-decision-log.md)

## After the release

Three follow-ups become possible and are outside this plan:

- **A headless host**
- **A cross-platform UI**, with the findings in [avalonia-experiment-findings](../01-current-state/avalonia-experiment-findings.md) as a starting point
- **Vendor drivers on other systems**, for vendors that ship the libraries
