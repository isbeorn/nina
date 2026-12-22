---
title: Roadmap board for the 3.x prework and the version 4 line
tags:
  - index
  - roadmap
  - version-4
area: roadmap
status: active
contentType: Landing
---

# Roadmap board for the 3.x prework and the version 4 line

This board tracks the work of all 3 architecture plans as 101 entries, each sized for one pull request. Twenty-seven entries are prework that can be done on 3.x now. Seventy-four entries are work on the version 4 line, in 4 stages. Seven activities are not pull requests and are tracked beside them. The status column on this page is the only place where the progress of pull requests is recorded. Whether each deliverable behind a pull request is complete, with evidence, is recorded in the work items of [00-Work-Items-Index](../work-items/00-Work-Items-Index.md).

## How to use the board

- **Start work**: pick an entry whose dependencies are merged, set its status to "Started"
- **Open a pull request**: name the entry in the description, set the status to "In review" and add the link
- **Merge**: check the entry's "done when", set the status to "Merged"
- **After each change**: run the progress tool of [work-item-conventions](../work-items/work-item-conventions.md), which rebuilds the public page [version-4-roadmap](../version-4-roadmap.md) from this board

[roadmap-entry-conventions](roadmap-entry-conventions.md) defines the fields, the status values, the size classes and the rules for splitting or adding entries.

## Overview

| Part | Entries | Note |
| --- | ---: | --- |
| Prework on 3.x | 27 | [v3-prework](v3-prework.md) |
| Version 4, stage 1, opening the line | 11 | [v4-stage-1-opening-the-line](v4-stage-1-opening-the-line.md) |
| Version 4, stage 2, foundation | 18 | [v4-stage-2-foundation](v4-stage-2-foundation.md) |
| Version 4, stage 3, middle layers | 26 | [v4-stage-3-middle-layers](v4-stage-3-middle-layers.md) |
| Version 4, stage 4, top and release | 19 | [v4-stage-4-top-and-release](v4-stage-4-top-and-release.md) |

## Activities that are not pull requests

Seven activities gate entries without being code. An activity starts after the entries it checks and gates later ones:

| ID | Activity | Starts after | Needed for | Status |
| --- | --- | --- | --- | --- |
| A1 | The current 3.x nightly is released as stable, 3.x moves to a release branch and `develop` becomes version 4 | P24 | V01 | Open |
| A2 | Hardware pass per driver family on the 3.x core plugins, by nightly testers | P15 to P20 | P21 | Open |
| A3 | Validation of NINA v2 on real data, by the owner and nightly testers | V21, V65 | V58 | Open |
| A4 | Hardware pass per driver family on the version 4 core plugins | V34, V35 | V60 | Open |
| A5 | Migration files from nightly testers are added to the corpus, and each reported failure becomes a corpus file | V02, V65 | V60 | Open |
| A6 | Core plugins are published to the plugin repository, for 3.x and for the `4.0.0` folder | P21, V35 | V62 | Open |
| A7 | The plugin list of the website is checked to return the versions for both lines, and corrected if it does not, see [upgrade-from-3x](../headless-core/03-target-design/upgrade-from-3x.md) | none | V65 | Open |

## Prework on 3.x

Entries are described in [v3-prework](v3-prework.md). Sixteen of them have no dependency and can start at once.

| ID | Entry | Depends on | Size | Status | Pull request |
| --- | --- | --- | --- | --- | --- |
| P01 | Remove unused code and the x86 save bridge | none | M | Open | |
| P02 | Read operation results in slew, focuser, filter and flip instructions | none | M | Open | |
| P03 | Log unobserved task failures and fix async defects that change no interface | none | M | Open | |
| P04 | Failure and timeout injection in the simulator devices | none | M | Open | |
| P05 | Dependency and code health reports in CI | none | M | Open | |
| P06 | Public API baseline, difference tool and removal list | none | M | Open | |
| P07 | Migration corpus from real 3.x installations | none | M | Open | |
| P08 | Linux and threading spikes with recorded answers | none | M | Open | |
| P09 | SOFA and NOVAS native builds for Linux | none | M | Open | |
| P10 | Image pipeline reference data and gate thresholds | none | M | Open | |
| P11 | Image pipeline benchmarks and a repeatable capture | P01, P06, P10 | M | Open | |
| P12 | Benchmarks for the optimization candidates | none | M | Open | |
| P13 | Loader support for core plugins | none | L | Open | |
| P27 | Core plugin updates from the NINA repository | P13 | M | Open | |
| P14 | Equipment providers for every driver family | none | L | Open | |
| P15 | First core plugin as the pilot | P13, P14 | L | Open | |
| P16 | Core plugins for the vendor SDK families, batch 1 | P15 | L | Open | |
| P17 | Core plugins for the vendor SDK families, batch 2 | P15 | L | Open | |
| P18 | Core plugin for the ToupTek-alike family | P15 | L | Open | |
| P19 | Core plugins for Canon and Nikon | P15 | L | Open | |
| P20 | Core plugin for ASCOM COM drivers | P15, P25 | L | Open | |
| P21 | Remaining driver plugins and the closing check | P16, P17, P18, P19, P20, P27, A2 | L | Open | |
| P22 | Repeatable usage scan of published plugins | P06 | M | Open | |
| P23 | UI smoke suite on the running application | none | L | Open | |
| P24 | Unknown sequence entities keep their content | none | L | Open | |
| P25 | Separate the ASCOM device classes from COM | none | M | Open | |
| P26 | Exit report of the guard rails | P04, P05, P06, P07, P08, P09, P12, P22, P23, P24 | M | Open | |

## Version 4, stage 1, opening the line

Entries are described in [v4-stage-1-opening-the-line](v4-stage-1-opening-the-line.md). The stage starts with activity A1.

| ID | Entry | Depends on | Size | Status | Pull request |
| --- | --- | --- | --- | --- | --- |
| V01 | Open the version 4 line | A1, P13, P24 | M | Open | |
| V65 | Seamless upgrade from 3.x to version 4 | V01, V02, V03, A7 | M | Open | |
| V02 | Migration framework with corpus tests | V01, P07 | L | Open | |
| V03 | Settings store replaces `Properties.Settings` in the host | V02, P08 | L | Open | |
| V04 | Plugin settings sections and the import helper for 3.x values | V03 | M | Open | |
| V05 | One MVVM stack across the solution | V01, P23 | M | Open | |
| V06 | Remove members marked obsolete outside the sequencer | V02, V05 | L | Open | |
| V07 | Build conventions for nullable and async code | V01, P05 | M | Open | |
| V63 | NINA.Application opens as an empty layer | V07 | M | Open | |
| V08 | Pixel core project with frame types, pool and leases | V01 | L | Open | |
| V09 | Pixel core primitives, benchmarks and package | V08, P11 | M | Open | |

## Version 4, stage 2, foundation

Entries are described in [v4-stage-2-foundation](v4-stage-2-foundation.md). The foundation libraries (V10 to V19, with the database in V14a) and the pixel core work (V20 to V24) run side by side until V25 joins them through V18.

| ID | Entry | Depends on | Size | Status | Pull request |
| --- | --- | --- | --- | --- | --- |
| V10 | UI seams with WPF implementations | V05 | L | Open | |
| V11 | Neutral color, point and vector types | V02 | L | Open | |
| V12 | Icons as path data with a headless catalog | V01, P08 | L | Open | |
| V13 | Platform services and one native loader | V01, P09 | M | Open | |
| V14a | Database layer on Microsoft.Data.Sqlite | V02, P08 | L | Open | |
| V14b | NINA.Core becomes headless | V10, V11, V12, V13, V14a | XL | Open | |
| V15 | NINA.Profile and NINA.Astrometry become headless, and the Linux job starts | V14b, V08 | L | Open | |
| V66 | Replaceable clock in the foundation libraries | V15 | M | Open | |
| V16 | Failure contract types and the notification boundary | V10 | M | Open | |
| V17 | Nullable reference types in the foundation libraries | V15, V07 | XL | Open | |
| V18 | Replace the Accord math and statistics packages | V14b | M | Open | |
| V19 | Split `CoreUtil`, and logging and HTTP on measured numbers | V14b, P12 | M | Open | |
| V20 | NINA v2 star detection in the pixel core | V09, P10 | L | Open | |
| V21 | Frame-based detector contract, and NINA v1 leaves | V20 | L | Open | |
| V22 | Stretch and debayer on arrays | V21, P10 | L | Open | |
| V23 | Rendering into core buffers | V22 | L | Open | |
| V24 | Edge, line and contrast analysis in the pixel core | V09, P10 | L | Open | |
| V25 | Last callers of the Accord fork, and the fork leaves | V18, V23, V24 | L | Open | |

## Version 4, stage 3, middle layers

Entries are described in [v4-stage-3-middle-layers](v4-stage-3-middle-layers.md). The pipeline track (V26 to V31) and the device contracts (V32a to V35) can run side by side; the headless conversions follow the reference chain.

| ID | Entry | Depends on | Size | Status | Pull request |
| --- | --- | --- | --- | --- | --- |
| V26 | Frame pipeline service with pooled, leased frames | V23, V63 | L | Open | |
| V27 | Block-wise FITS writer and per-frame diagnostics | V26, P10 | M | Open | |
| V28 | Viewport image panel on a region renderer | V25, V26 | L | Open | |
| V29 | Inspection features, thumbnails and history on the viewport | V28 | M | Open | |
| V30 | Image events per subscriber with neutral payloads | V26 | L | Open | |
| V31 | Render operation and annotator contract, and `IRenderedImage` leaves | V25, V28, V30, P06 | L | Open | |
| V32a | Device connection model and the camera contract | V16, V17, V66, P04, P21 | XL | Open | |
| V32b | Contracts for mount, dome, rotator, guider and safety monitor | V32a | L | Open | |
| V32c | Contracts for focuser, filter wheel, flat device, switch and weather | V32a | L | Open | |
| V33 | Device poller with a time limit and a worker per device | V32b, V32c, P12 | L | Open | |
| V34 | Core plugins on the version 4 contracts, batch 1 | V33 | L | Open | |
| V35 | Core plugins on the version 4 contracts, batch 2 | V33 | L | Open | |
| V36 | NINA.Image becomes headless | V15, V18, V25, V31 | L | Open | |
| V37 | NINA.MGEN on neutral types, and nullable in the image layer | V36, V07 | L | Open | |
| V38a | Driver code without WPF | V10, V11, V13, V32c | L | Open | |
| V38b | NINA.Equipment becomes headless | V34, V35, V37, V38a | L | Open | |
| V39 | NINA.PlateSolving becomes headless | V38b | M | Open | |
| V40 | Nullable reference types in devices and solvers | V39, V07 | XL | Open | |
| V41a | Links from the application layer to the sequencer and to WPF imaging are cut | V36 | L | Open | |
| V41b | NINA.Application takes the logic layer | V39, V41a, V63 | XL | Open | |
| V42 | View models without WPF, and NINA.WPF.Base holds views only | V41b, V31 | L | Open | |
| V43 | Mediator operations throw, and routines report their failures | V32b, V32c, V41b | L | Open | |
| V44 | Startup and timers follow use | V41b, P12 | M | Open | |
| V67 | Devices, solvers and the application layer on the clock | V66, V33, V41b | L | Open | |
| V45 | Catalog search and survey cache on measured numbers | V41b, P12 | M | Open | |
| V46 | Nullable reference types in the application layer | V42, V43, V07 | L | Open | |

## Version 4, stage 4, top and release

Entries are described in [v4-stage-4-top-and-release](v4-stage-4-top-and-release.md).

| ID | Entry | Depends on | Size | Status | Pull request |
| --- | --- | --- | --- | --- | --- |
| V47 | NINA.Sequencer.WPF takes the sequencer views | V42, V12 | XL | Open | |
| V48 | NINA.Sequencer becomes headless | V47 | L | Open | |
| V68 | Sequencer on the clock | V48, V67 | L | Open | |
| V49 | Sequence failure policy | V43, V48 | L | Open | |
| V50 | Save failure setting and the failure summary | V49, V30 | L | Open | |
| V51 | Sequence validation and watchdogs on measured numbers | V48, P12 | M | Open | |
| V52 | Obsolete sequencer members after review, and nullable in the sequencer | V49, V07 | XL | Open | |
| V53a | Headless plugin loader | V48, V01 | L | Open | |
| V53b | Headless composition and view contributions | V53a | L | Open | |
| V54 | Concurrent plugin loading | V53b, V04 | M | Open | |
| V64 | Supported contract surface for plugins | V53b, P06, P22 | L | Open | |
| V55 | Plugin packages, API baseline and template | V64 | M | Open | |
| V56 | Nullable reference types in the plugin system and the application | V53b, V07 | M | Open | |
| V57 | Guide for plugin authors | V55, P06, P22 | M | Open | |
| V58 | Detector settings migration and the NINA v2 validation report | V21, V02, P10, A3 | M | Open | |
| V59 | Simulated night with failures | V50, V53b, V68 | M | Open | |
| V60 | Final scans and the release report | V04, V06, V65, V19, V27, V29, V40, V44, V45, V46, V51, V52, V54, V56, V57, V58, V59, V61, V62, P02, P03, P26, A4, A5 | M | Open | |
| V61 | Repository and user documentation for version 4 | V56 | M | Open | |
| V62 | Package publication for the version 4 package set | V55, A6 | M | Open | |

## The two longest chains

Two chains of dependencies decide how early version 4 can be released. They count entries and not effort, and they meet at V38b.

- **Through the pixel core, 24 entries**: V01, V08, V09, V20, V21, V22, V23, V25, V28, V31, V36, V37, V38b, V39, V41b, V42, V47, V48, V53a, V53b, V64, V55, V57, V60. The branch V23, V26, V28 has the same length
- **Through the foundation libraries, 22 entries**: V01, V05, V10, V14b, V15, V17, V32a, V32b, V33, V34, V38b, V39, V41b, V42, V47, V48, V53a, V53b, V64, V55, V57, V60

V36 joins the pipeline track with V15 and V18 from the foundation track. The chains got longer than in the first cut because 5 entries were divided; the work in them is the same, except for V64. Work outside both chains, such as the optimization entries and the documentation, can move without delaying the release as long as it is done before V60.

## Open points

Every subject that the plans name has an entry. No proposal waits for the owner.

The answers to the closed proposals are in [proposals-for-the-owner](../proposals-for-the-owner.md). The open details that the decisions left are listed per plan in [open-questions](../image-pipeline/06-open-items/open-questions.md), [headless-open-questions](../headless-core/05-open-items/headless-open-questions.md) and [code-health-open-questions](../code-health/05-open-items/code-health-open-questions.md).

## The plans behind the board

- [version-4-strategy](../version-4-strategy.md): the rules all plans share and the release gates
- [roadmap](../image-pipeline/05-milestones/roadmap.md): image pipeline milestones `M0` to `M8`
- [headless-roadmap](../headless-core/04-milestones/headless-roadmap.md): headless milestones `H0` to `H8` and the driver prework
- [code-health-roadmap](../code-health/04-milestones/code-health-roadmap.md): workstreams `C1` to `C6`
