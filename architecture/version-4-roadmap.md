---
title: Roadmap to N.I.N.A. 4.0
tags:
  - roadmap
  - version-4
area: roadmap
status: active
contentType: Landing
---

# Roadmap to N.I.N.A. 4.0

Version 4 rebuilds the foundation of N.I.N.A. once, so that plugins, drivers and new features have a stable base afterwards. This page shows what changes, who is affected and how far the work is.

> **Status: planning.** The plan is being finalized, and no version 4 work has started. There is no release date. The order of the work is fixed; the calendar is not.

**Jump to:** [Progress](#progress) | [Imagers](#if-you-use-nina) | [Plugin authors](#if-you-write-plugins) | [Contributors](#if-you-want-to-contribute) | [The road](#the-road-to-40)

## Why a version 4

Four goals drive the work:

- **Reliable nights**: a slew, filter change or save that fails is reported to the sequence and to you. Today some failures go unnoticed
- **A faster image path**: frames are saved, analyzed and displayed without waiting for each other, and star detection is replaced by a new detector
- **Drivers that update on their own**: each camera or device vendor becomes a bundled plugin, so a driver update needs no new N.I.N.A. release
- **A clean base for the future**: the core libraries stop depending on Windows and its user interface, and outdated code is removed

Breaking changes are made together in 4.0, so that they do not continue in later versions.

## If you use N.I.N.A.

| Question | Answer |
| --- | --- |
| Can I keep using 3.x? | Yes. 3.x keeps getting fixes and small features while version 4 is built |
| How do I get version 4? | Through the normal update, like every version before. It replaces 3.x |
| What happens to my profiles and settings? | Version 4 copies and converts them on the first start. Your 3.x data stays as it was |
| Can I go back to 3.x? | Yes. Uninstall version 4 and install 3.x again; it finds its own profiles, settings and plugins from before the update |
| Do my sequences still work? | Sequences, templates and targets are shared by both versions. An instruction that one version does not know is kept in the file |
| Do my plugins work? | Not without an update. Every plugin has to be rebuilt by its author for version 4, so early builds have few plugins. After the update a list shows which of your plugins are available |
| Does my equipment work? | The drivers that ship with N.I.N.A. move to version 4 with it. Testers confirm each vendor on real hardware |
| Will there be a Linux or macOS version? | Not in 4.0. The libraries are built and tested on Linux, but the application stays a Windows application |

For imaging nights, stay on 3.x until 4.0 is released. If you use the nightly channel, the first version 4 nightly arrives as a normal update; change to the release channel if you do not want it.

## If you write plugins

Every 3.x plugin needs a rebuild and code changes. In return, the contracts are meant to stay after 4.0. A small break in a later version stays possible and is named in the release notes.

| Preview packages after | You can start to port |
| --- | --- |
| Stage 1 | Settings |
| Stage 3, devices and solvers | Camera, focuser and other device plugins, and plate solvers |
| Stage 4, sequencer | Instructions, triggers and conditions with their templates |
| Stage 4, plugin system | Everything; the guide is complete |

- **Nothing to port yet**: wait for the first preview packages
- **Keep the names**: the assembly, type and property names of your instructions are stored in sequence files
- **Early reading**: [what changes for plugin authors](headless-core/03-target-design/what-changes-for-plugin-authors.md)
- **Your chance to shape it**: if your plugin needs reflection to reach something in N.I.N.A., tell us on [Discord](https://discord.gg/nighttime-imaging). That is a gap we want to close before 4.0

## If you want to contribute

Entries open for work when the planning status at the top changes. Until then, a review of the plan helps most.

| You can | What helps |
| --- | --- |
| Write C# | Pick an entry under [next in line](#next-in-line). Each fits one pull request |
| Test equipment | Confirm connect, operate, stop and disconnect for the devices you own |
| Share files | 3.x profiles, sequences and databases with personal data removed become test files for the conversion |
| Share images | Real frames help to validate the new star detection |
| Write | The user documentation is in [nina.docs](https://github.com/isbeorn/nina.docs) |

Say on [Discord](https://discord.gg/nighttime-imaging) or in an issue which entry you want to take before you start, and read the [contribution guide](../CONTRIBUTING.md).

## The road to 4.0

```mermaid
flowchart LR
  P["Prework on 3.x<br/>Safety net and driver plugins"] --> R{{"3.x stable release<br/>develop becomes 4.0"}}
  R --> S1["Stage 1<br/>Open the line"]
  S1 --> S2["Stage 2<br/>Foundation"]
  S2 --> S3["Stage 3<br/>Images, devices, application"]
  S3 --> S4["Stage 4<br/>Sequencer, plugins, release"]
  S4 --> G{{"Release gates"}}
  G --> V(["N.I.N.A. 4.0"])
```

| Stage | What it brings |
| --- | --- |
| Prework on 3.x | Tests, measurements and drivers as plugins. Part of it reaches 3.x users, such as failures that are reported and sequences that keep unknown instructions |
| 1. Open the line | Seamless update from 3.x, conversion of the 3.x data and a new settings store |
| 2. Foundation | Core libraries without Windows dependencies and the new star detection |
| 3. Images, devices, application | The new image pipeline and image panel, and device connections that recover from a driver that hangs |
| 4. Sequencer, plugins, release | Clear failure rules in sequences, the final plugin contracts and the guide for authors |

The stages overlap: an entry can start as soon as the entries it depends on are merged.

### What has to hold before the release

4.0 is released when these conditions hold, not on a date:

- The update from 3.x works and leaves the 3.x data unchanged, and all test profiles and databases convert
- Sequences pass between both versions without losing content
- Star detection is validated on real images, and the image path meets its performance targets
- A simulated night with injected failures reports every one of them
- The core libraries and a simulated sequence run on Linux in the automated tests
- The guide for plugin authors is complete

## Progress

<!-- roadmap:start -->

| Part | State | Merged | In work | Open |
| --- | --- | ---: | ---: | ---: |
| Prework on 3.x | Not started | 0 of 27 | 0 | 27 |
| Stage 1: open the line | Not started | 0 of 11 | 0 | 11 |
| Stage 2: foundation | Not started | 0 of 18 | 0 | 18 |
| Stage 3: images, devices, application | Not started | 0 of 26 | 0 | 26 |
| Stage 4: sequencer, plugins, release | Not started | 0 of 19 | 0 | 19 |
| **All** | **0%** | **0 of 101** | **0** | **101** |

An entry is one pull request. The number of entries does not say how much time is left, because entries differ in size: M is up to about 50 files, L up to about 150 and XL more.

### Next in line

These entries wait for no other entry. Whether work is open is stated at the top of the page:

| Entry | Title | Size |
| --- | --- | --- |
| [P01](roadmap/v3-prework.md#p01-remove-unused-code-and-the-x86-save-bridge) | Remove unused code and the x86 save bridge | M |
| [P02](roadmap/v3-prework.md#p02-read-operation-results-in-slew-focuser-filter-and-flip-instructions) | Read operation results in slew, focuser, filter and flip instructions | M |
| [P03](roadmap/v3-prework.md#p03-log-unobserved-task-failures-and-fix-async-defects-that-change-no-interface) | Log unobserved task failures and fix async defects that change no interface | M |
| [P04](roadmap/v3-prework.md#p04-failure-and-timeout-injection-in-the-simulator-devices) | Failure and timeout injection in the simulator devices | M |
| [P05](roadmap/v3-prework.md#p05-dependency-and-code-health-reports-in-ci) | Dependency and code health reports in CI | M |
| [P06](roadmap/v3-prework.md#p06-public-api-baseline-difference-tool-and-removal-list) | Public API baseline, difference tool and removal list | M |
| [P07](roadmap/v3-prework.md#p07-migration-corpus-from-real-3x-installations) | Migration corpus from real 3.x installations | M |
| [P08](roadmap/v3-prework.md#p08-linux-and-threading-spikes-with-recorded-answers) | Linux and threading spikes with recorded answers | M |
| [P09](roadmap/v3-prework.md#p09-sofa-and-novas-native-builds-for-linux) | SOFA and NOVAS native builds for Linux | M |
| [P10](roadmap/v3-prework.md#p10-image-pipeline-reference-data-and-gate-thresholds) | Image pipeline reference data and gate thresholds | M |
| [P12](roadmap/v3-prework.md#p12-benchmarks-for-the-optimization-candidates) | Benchmarks for the optimization candidates | M |
| [P13](roadmap/v3-prework.md#p13-loader-support-for-core-plugins) | Loader support for core plugins | L |
| [P14](roadmap/v3-prework.md#p14-equipment-providers-for-every-driver-family) | Equipment providers for every driver family | L |
| [P23](roadmap/v3-prework.md#p23-ui-smoke-suite-on-the-running-application) | UI smoke suite on the running application | L |
| [P24](roadmap/v3-prework.md#p24-unknown-sequence-entities-keep-their-content) | Unknown sequence entities keep their content | L |
| [P25](roadmap/v3-prework.md#p25-separate-the-ascom-device-classes-from-com) | Separate the ASCOM device classes from COM | M |

### All entries

<details>
<summary>Prework on 3.x: 0 of 27 merged</summary>

| Entry | Title | Size | Status | Pull request |
| --- | --- | --- | --- | --- |
| [P01](roadmap/v3-prework.md#p01-remove-unused-code-and-the-x86-save-bridge) | Remove unused code and the x86 save bridge | M | Open |  |
| [P02](roadmap/v3-prework.md#p02-read-operation-results-in-slew-focuser-filter-and-flip-instructions) | Read operation results in slew, focuser, filter and flip instructions | M | Open |  |
| [P03](roadmap/v3-prework.md#p03-log-unobserved-task-failures-and-fix-async-defects-that-change-no-interface) | Log unobserved task failures and fix async defects that change no interface | M | Open |  |
| [P24](roadmap/v3-prework.md#p24-unknown-sequence-entities-keep-their-content) | Unknown sequence entities keep their content | L | Open |  |
| [P04](roadmap/v3-prework.md#p04-failure-and-timeout-injection-in-the-simulator-devices) | Failure and timeout injection in the simulator devices | M | Open |  |
| [P05](roadmap/v3-prework.md#p05-dependency-and-code-health-reports-in-ci) | Dependency and code health reports in CI | M | Open |  |
| [P06](roadmap/v3-prework.md#p06-public-api-baseline-difference-tool-and-removal-list) | Public API baseline, difference tool and removal list | M | Open |  |
| [P07](roadmap/v3-prework.md#p07-migration-corpus-from-real-3x-installations) | Migration corpus from real 3.x installations | M | Open |  |
| [P08](roadmap/v3-prework.md#p08-linux-and-threading-spikes-with-recorded-answers) | Linux and threading spikes with recorded answers | M | Open |  |
| [P09](roadmap/v3-prework.md#p09-sofa-and-novas-native-builds-for-linux) | SOFA and NOVAS native builds for Linux | M | Open |  |
| [P10](roadmap/v3-prework.md#p10-image-pipeline-reference-data-and-gate-thresholds) | Image pipeline reference data and gate thresholds | M | Open |  |
| [P11](roadmap/v3-prework.md#p11-image-pipeline-benchmarks-and-a-repeatable-capture) | Image pipeline benchmarks and a repeatable capture | M | Open |  |
| [P12](roadmap/v3-prework.md#p12-benchmarks-for-the-optimization-candidates) | Benchmarks for the optimization candidates | M | Open |  |
| [P22](roadmap/v3-prework.md#p22-repeatable-usage-scan-of-published-plugins) | Repeatable usage scan of published plugins | M | Open |  |
| [P23](roadmap/v3-prework.md#p23-ui-smoke-suite-on-the-running-application) | UI smoke suite on the running application | L | Open |  |
| [P26](roadmap/v3-prework.md#p26-exit-report-of-the-guard-rails) | Exit report of the guard rails | M | Open |  |
| [P13](roadmap/v3-prework.md#p13-loader-support-for-core-plugins) | Loader support for core plugins | L | Open |  |
| [P27](roadmap/v3-prework.md#p27-core-plugin-updates-from-the-nina-repository) | Core plugin updates from the NINA repository | M | Open |  |
| [P14](roadmap/v3-prework.md#p14-equipment-providers-for-every-driver-family) | Equipment providers for every driver family | L | Open |  |
| [P25](roadmap/v3-prework.md#p25-separate-the-ascom-device-classes-from-com) | Separate the ASCOM device classes from COM | M | Open |  |
| [P15](roadmap/v3-prework.md#p15-first-core-plugin-as-the-pilot) | First core plugin as the pilot | L | Open |  |
| [P16](roadmap/v3-prework.md#p16-core-plugins-for-the-vendor-sdk-families-batch-1) | Core plugins for the vendor SDK families, batch 1 | L | Open |  |
| [P17](roadmap/v3-prework.md#p17-core-plugins-for-the-vendor-sdk-families-batch-2) | Core plugins for the vendor SDK families, batch 2 | L | Open |  |
| [P18](roadmap/v3-prework.md#p18-core-plugin-for-the-touptek-alike-family) | Core plugin for the ToupTek-alike family | L | Open |  |
| [P19](roadmap/v3-prework.md#p19-core-plugins-for-canon-and-nikon) | Core plugins for Canon and Nikon | L | Open |  |
| [P20](roadmap/v3-prework.md#p20-core-plugin-for-ascom-com-drivers) | Core plugin for ASCOM COM drivers | L | Open |  |
| [P21](roadmap/v3-prework.md#p21-remaining-driver-plugins-and-the-closing-check) | Remaining driver plugins and the closing check | L | Open |  |

</details>

<details>
<summary>Stage 1: open the line: 0 of 11 merged</summary>

| Entry | Title | Size | Status | Pull request |
| --- | --- | --- | --- | --- |
| [V01](roadmap/v4-stage-1-opening-the-line.md#v01-open-the-version-4-line) | Open the version 4 line | M | Open |  |
| [V65](roadmap/v4-stage-1-opening-the-line.md#v65-seamless-upgrade-from-3x-to-version-4) | Seamless upgrade from 3.x to version 4 | M | Open |  |
| [V02](roadmap/v4-stage-1-opening-the-line.md#v02-migration-framework-with-corpus-tests) | Migration framework with corpus tests | L | Open |  |
| [V03](roadmap/v4-stage-1-opening-the-line.md#v03-settings-store-replaces-propertiessettings-in-the-host) | Settings store replaces `Properties.Settings` in the host | L | Open |  |
| [V04](roadmap/v4-stage-1-opening-the-line.md#v04-plugin-settings-sections-and-the-import-helper-for-3x-values) | Plugin settings sections and the import helper for 3.x values | M | Open |  |
| [V05](roadmap/v4-stage-1-opening-the-line.md#v05-one-mvvm-stack-across-the-solution) | One MVVM stack across the solution | M | Open |  |
| [V06](roadmap/v4-stage-1-opening-the-line.md#v06-remove-members-marked-obsolete-outside-the-sequencer) | Remove members marked obsolete outside the sequencer | L | Open |  |
| [V07](roadmap/v4-stage-1-opening-the-line.md#v07-build-conventions-for-nullable-and-async-code) | Build conventions for nullable and async code | M | Open |  |
| [V63](roadmap/v4-stage-1-opening-the-line.md#v63-ninaapplication-opens-as-an-empty-layer) | NINA.Application opens as an empty layer | M | Open |  |
| [V08](roadmap/v4-stage-1-opening-the-line.md#v08-pixel-core-project-with-frame-types-pool-and-leases) | Pixel core project with frame types, pool and leases | L | Open |  |
| [V09](roadmap/v4-stage-1-opening-the-line.md#v09-pixel-core-primitives-benchmarks-and-package) | Pixel core primitives, benchmarks and package | M | Open |  |

</details>

<details>
<summary>Stage 2: foundation: 0 of 18 merged</summary>

| Entry | Title | Size | Status | Pull request |
| --- | --- | --- | --- | --- |
| [V10](roadmap/v4-stage-2-foundation.md#v10-ui-seams-with-wpf-implementations) | UI seams with WPF implementations | L | Open |  |
| [V11](roadmap/v4-stage-2-foundation.md#v11-neutral-color-point-and-vector-types) | Neutral color, point and vector types | L | Open |  |
| [V12](roadmap/v4-stage-2-foundation.md#v12-icons-as-path-data-with-a-headless-catalog) | Icons as path data with a headless catalog | L | Open |  |
| [V13](roadmap/v4-stage-2-foundation.md#v13-platform-services-and-one-native-loader) | Platform services and one native loader | M | Open |  |
| [V14a](roadmap/v4-stage-2-foundation.md#v14a-database-layer-on-microsoftdatasqlite) | Database layer on Microsoft.Data.Sqlite | L | Open |  |
| [V14b](roadmap/v4-stage-2-foundation.md#v14b-ninacore-becomes-headless) | NINA.Core becomes headless | XL | Open |  |
| [V15](roadmap/v4-stage-2-foundation.md#v15-ninaprofile-and-ninaastrometry-become-headless-and-the-linux-job-starts) | NINA.Profile and NINA.Astrometry become headless, and the Linux job starts | L | Open |  |
| [V66](roadmap/v4-stage-2-foundation.md#v66-replaceable-clock-in-the-foundation-libraries) | Replaceable clock in the foundation libraries | M | Open |  |
| [V16](roadmap/v4-stage-2-foundation.md#v16-failure-contract-types-and-the-notification-boundary) | Failure contract types and the notification boundary | M | Open |  |
| [V17](roadmap/v4-stage-2-foundation.md#v17-nullable-reference-types-in-the-foundation-libraries) | Nullable reference types in the foundation libraries | XL | Open |  |
| [V18](roadmap/v4-stage-2-foundation.md#v18-replace-the-accord-math-and-statistics-packages) | Replace the Accord math and statistics packages | M | Open |  |
| [V19](roadmap/v4-stage-2-foundation.md#v19-split-coreutil-and-logging-and-http-on-measured-numbers) | Split `CoreUtil`, and logging and HTTP on measured numbers | M | Open |  |
| [V20](roadmap/v4-stage-2-foundation.md#v20-nina-v2-star-detection-in-the-pixel-core) | NINA v2 star detection in the pixel core | L | Open |  |
| [V21](roadmap/v4-stage-2-foundation.md#v21-frame-based-detector-contract-and-nina-v1-leaves) | Frame-based detector contract, and NINA v1 leaves | L | Open |  |
| [V22](roadmap/v4-stage-2-foundation.md#v22-stretch-and-debayer-on-arrays) | Stretch and debayer on arrays | L | Open |  |
| [V23](roadmap/v4-stage-2-foundation.md#v23-rendering-into-core-buffers) | Rendering into core buffers | L | Open |  |
| [V24](roadmap/v4-stage-2-foundation.md#v24-edge-line-and-contrast-analysis-in-the-pixel-core) | Edge, line and contrast analysis in the pixel core | L | Open |  |
| [V25](roadmap/v4-stage-2-foundation.md#v25-last-callers-of-the-accord-fork-and-the-fork-leaves) | Last callers of the Accord fork, and the fork leaves | L | Open |  |

</details>

<details>
<summary>Stage 3: images, devices, application: 0 of 26 merged</summary>

| Entry | Title | Size | Status | Pull request |
| --- | --- | --- | --- | --- |
| [V26](roadmap/v4-stage-3-middle-layers.md#v26-frame-pipeline-service-with-pooled-leased-frames) | Frame pipeline service with pooled, leased frames | L | Open |  |
| [V27](roadmap/v4-stage-3-middle-layers.md#v27-block-wise-fits-writer-and-per-frame-diagnostics) | Block-wise FITS writer and per-frame diagnostics | M | Open |  |
| [V28](roadmap/v4-stage-3-middle-layers.md#v28-viewport-image-panel-on-a-region-renderer) | Viewport image panel on a region renderer | L | Open |  |
| [V29](roadmap/v4-stage-3-middle-layers.md#v29-inspection-features-thumbnails-and-history-on-the-viewport) | Inspection features, thumbnails and history on the viewport | M | Open |  |
| [V30](roadmap/v4-stage-3-middle-layers.md#v30-image-events-per-subscriber-with-neutral-payloads) | Image events per subscriber with neutral payloads | L | Open |  |
| [V31](roadmap/v4-stage-3-middle-layers.md#v31-render-operation-and-annotator-contract-and-irenderedimage-leaves) | Render operation and annotator contract, and `IRenderedImage` leaves | L | Open |  |
| [V32a](roadmap/v4-stage-3-middle-layers.md#v32a-device-connection-model-and-the-camera-contract) | Device connection model and the camera contract | XL | Open |  |
| [V32b](roadmap/v4-stage-3-middle-layers.md#v32b-contracts-for-mount-dome-rotator-guider-and-safety-monitor) | Contracts for mount, dome, rotator, guider and safety monitor | L | Open |  |
| [V32c](roadmap/v4-stage-3-middle-layers.md#v32c-contracts-for-focuser-filter-wheel-flat-device-switch-and-weather) | Contracts for focuser, filter wheel, flat device, switch and weather | L | Open |  |
| [V33](roadmap/v4-stage-3-middle-layers.md#v33-device-poller-with-a-time-limit-and-a-worker-per-device) | Device poller with a time limit and a worker per device | L | Open |  |
| [V34](roadmap/v4-stage-3-middle-layers.md#v34-core-plugins-on-the-version-4-contracts-batch-1) | Core plugins on the version 4 contracts, batch 1 | L | Open |  |
| [V35](roadmap/v4-stage-3-middle-layers.md#v35-core-plugins-on-the-version-4-contracts-batch-2) | Core plugins on the version 4 contracts, batch 2 | L | Open |  |
| [V36](roadmap/v4-stage-3-middle-layers.md#v36-ninaimage-becomes-headless) | NINA.Image becomes headless | L | Open |  |
| [V37](roadmap/v4-stage-3-middle-layers.md#v37-ninamgen-on-neutral-types-and-nullable-in-the-image-layer) | NINA.MGEN on neutral types, and nullable in the image layer | L | Open |  |
| [V38a](roadmap/v4-stage-3-middle-layers.md#v38a-driver-code-without-wpf) | Driver code without WPF | L | Open |  |
| [V38b](roadmap/v4-stage-3-middle-layers.md#v38b-ninaequipment-becomes-headless) | NINA.Equipment becomes headless | L | Open |  |
| [V39](roadmap/v4-stage-3-middle-layers.md#v39-ninaplatesolving-becomes-headless) | NINA.PlateSolving becomes headless | M | Open |  |
| [V40](roadmap/v4-stage-3-middle-layers.md#v40-nullable-reference-types-in-devices-and-solvers) | Nullable reference types in devices and solvers | XL | Open |  |
| [V41a](roadmap/v4-stage-3-middle-layers.md#v41a-links-from-the-application-layer-to-the-sequencer-and-to-wpf-imaging-are-cut) | Links from the application layer to the sequencer and to WPF imaging are cut | L | Open |  |
| [V41b](roadmap/v4-stage-3-middle-layers.md#v41b-ninaapplication-takes-the-logic-layer) | NINA.Application takes the logic layer | XL | Open |  |
| [V42](roadmap/v4-stage-3-middle-layers.md#v42-view-models-without-wpf-and-ninawpfbase-holds-views-only) | View models without WPF, and NINA.WPF.Base holds views only | L | Open |  |
| [V43](roadmap/v4-stage-3-middle-layers.md#v43-mediator-operations-throw-and-routines-report-their-failures) | Mediator operations throw, and routines report their failures | L | Open |  |
| [V44](roadmap/v4-stage-3-middle-layers.md#v44-startup-and-timers-follow-use) | Startup and timers follow use | M | Open |  |
| [V67](roadmap/v4-stage-3-middle-layers.md#v67-devices-solvers-and-the-application-layer-on-the-clock) | Devices, solvers and the application layer on the clock | L | Open |  |
| [V45](roadmap/v4-stage-3-middle-layers.md#v45-catalog-search-and-survey-cache-on-measured-numbers) | Catalog search and survey cache on measured numbers | M | Open |  |
| [V46](roadmap/v4-stage-3-middle-layers.md#v46-nullable-reference-types-in-the-application-layer) | Nullable reference types in the application layer | L | Open |  |

</details>

<details>
<summary>Stage 4: sequencer, plugins, release: 0 of 19 merged</summary>

| Entry | Title | Size | Status | Pull request |
| --- | --- | --- | --- | --- |
| [V47](roadmap/v4-stage-4-top-and-release.md#v47-ninasequencerwpf-takes-the-sequencer-views) | NINA.Sequencer.WPF takes the sequencer views | XL | Open |  |
| [V48](roadmap/v4-stage-4-top-and-release.md#v48-ninasequencer-becomes-headless) | NINA.Sequencer becomes headless | L | Open |  |
| [V68](roadmap/v4-stage-4-top-and-release.md#v68-sequencer-on-the-clock) | Sequencer on the clock | L | Open |  |
| [V49](roadmap/v4-stage-4-top-and-release.md#v49-sequence-failure-policy) | Sequence failure policy | L | Open |  |
| [V50](roadmap/v4-stage-4-top-and-release.md#v50-save-failure-setting-and-the-failure-summary) | Save failure setting and the failure summary | L | Open |  |
| [V51](roadmap/v4-stage-4-top-and-release.md#v51-sequence-validation-and-watchdogs-on-measured-numbers) | Sequence validation and watchdogs on measured numbers | M | Open |  |
| [V52](roadmap/v4-stage-4-top-and-release.md#v52-obsolete-sequencer-members-after-review-and-nullable-in-the-sequencer) | Obsolete sequencer members after review, and nullable in the sequencer | XL | Open |  |
| [V53a](roadmap/v4-stage-4-top-and-release.md#v53a-headless-plugin-loader) | Headless plugin loader | L | Open |  |
| [V53b](roadmap/v4-stage-4-top-and-release.md#v53b-headless-composition-and-view-contributions) | Headless composition and view contributions | L | Open |  |
| [V54](roadmap/v4-stage-4-top-and-release.md#v54-concurrent-plugin-loading) | Concurrent plugin loading | M | Open |  |
| [V64](roadmap/v4-stage-4-top-and-release.md#v64-supported-contract-surface-for-plugins) | Supported contract surface for plugins | L | Open |  |
| [V55](roadmap/v4-stage-4-top-and-release.md#v55-plugin-packages-api-baseline-and-template) | Plugin packages, API baseline and template | M | Open |  |
| [V56](roadmap/v4-stage-4-top-and-release.md#v56-nullable-reference-types-in-the-plugin-system-and-the-application) | Nullable reference types in the plugin system and the application | M | Open |  |
| [V57](roadmap/v4-stage-4-top-and-release.md#v57-guide-for-plugin-authors) | Guide for plugin authors | M | Open |  |
| [V58](roadmap/v4-stage-4-top-and-release.md#v58-detector-settings-migration-and-the-nina-v2-validation-report) | Detector settings migration and the NINA v2 validation report | M | Open |  |
| [V59](roadmap/v4-stage-4-top-and-release.md#v59-simulated-night-with-failures) | Simulated night with failures | M | Open |  |
| [V60](roadmap/v4-stage-4-top-and-release.md#v60-final-scans-and-the-release-report) | Final scans and the release report | M | Open |  |
| [V61](roadmap/v4-stage-4-top-and-release.md#v61-repository-and-user-documentation-for-version-4) | Repository and user documentation for version 4 | M | Open |  |
| [V62](roadmap/v4-stage-4-top-and-release.md#v62-package-publication-for-the-version-4-package-set) | Package publication for the version 4 package set | M | Open |  |

</details>

<!-- roadmap:end -->

## Where the details are

- [Version 4 ground rules](version-4-strategy.md): what may change, how the 2 lines run in parallel and the full release gates
- [Roadmap board](roadmap/00-Roadmap-Index.md): dependencies, size and status of every entry
- [Architecture notes](00-Architecture-Index.md): the designs and decisions

The progress section is generated from the board. Change the board and run `pwsh architecture/work-items/tool/Update-WorkItemProgress.ps1`; do not edit the section.
