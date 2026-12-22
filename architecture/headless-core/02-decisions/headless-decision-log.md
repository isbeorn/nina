---
title: Decisions for the headless core
tags:
  - decisions
  - adr
area: decisions
status: active
contentType: Reference
---

# Decisions for the headless core

Thirty-seven decisions are accepted. HD1 to HD4 fix the goal: every package up to and including `NINA.Plugin` becomes headless and platform-neutral, proven on Linux in continuous integration (CI). HD5 to HD9 put the work on a long-running version 4 line that may break interfaces and must migrate user data. HD10 to HD21 settle how. HD22 to HD28 govern plugin views. On 2026-12-20 the project owner revised HD17 and HD20 and added HD29 to HD31. On 2026-12-21 the owner revised HD11, HD13, HD17, HD26, HD29, HD30 and HD31, confirmed HD20 and added HD32 to HD34. On 2026-12-22 the owner clarified the wording of HD11, HD14 and HD17, accepted the rule for 3.x features in HD12 and added HD35 to HD37. Eight decisions differ from what the analysis recommended, and each entry says so.

## The goal

### HD1: the headless boundary includes NINA.Plugin

`NINA.Core`, `NINA.Profile`, `NINA.Astrometry`, `NINA.Image`, `NINA.MGEN`, `NINA.Equipment`, `NINA.PlateSolving`, `NINA.Sequencer` and `NINA.Plugin` end up without any Windows or WPF dependency.

- **Consequence for `NINA.WPF.Base`**: it is split. Mediators, services and view-model logic move into a headless package. Views and controls stay in Windows-only packages
- **Consequence for view models**: a view model is headless code. It may use `ICommand` and change notification and nothing from a UI framework
- **Consequence for plugins**: a host without a UI can load plugins and run their sequence entities

### HD2: done means headless on Linux in CI

The headless packages target plain `net10.0`. CI runs the headless test suite and one simulated sequence on Linux: simulator and Alpaca devices, file saving and a plugin load.

- **Drivers**: vendor SDK adapters and ASCOM COM drivers leave the headless packages and need not work on another platform, see HD16
- **Not included**: real equipment on Linux or macOS

### HD3: one breaking major release

The restructuring ships as one major release with a guide for plugin authors. HD5 to HD7 define that release as version 4.

### HD4: libraries only

The plan ends at headless, platform-neutral packages. It builds no console or service host and no cross-platform UI.

- **Consequence**: the simulated sequence in HD2 runs as an integration test, not as a product
- **`experiments/avalonia`**: out of scope; [avalonia-experiment-findings](../01-current-state/avalonia-experiment-findings.md) records what it shows about coupling

## The version 4 line

These decisions apply to this plan and to the image pipeline plan together. [version-4-strategy](../../version-4-strategy.md) describes them for both.

### HD5: version 4 is a long-running line on develop

Once the current 3.x nightly is released as stable, 3.x lives on a release branch and `develop` becomes version 4. Until then, prework such as this vault lives on a feature branch.

- **Consequence**: nightly builds from `develop` are version 4 builds from that point on
- **Exception**: the driver work in HD16 starts in the 3.x nightly cycle

### HD6: version 4 may break interfaces and cleans up outdated patterns

Plugin-facing interfaces do not have to stay backwards compatible. Bad or outdated design patterns are replaced, not wrapped.

- **Consequence**: no staged deprecation, no `[Obsolete]` period and no adapter whose only purpose is an old contract
- **Limits**: HD8 for user data and HD11 for sequence files
- **Working list**: [cleanup-candidates](../03-target-design/cleanup-candidates.md)

### HD7: the plugin folder becomes 4.0.0

The versioned plugin folder (`NINA.Plugin/Constants.cs:26`) is bumped to `4.0.0`. Version 4 starts with an empty plugin set, and 3.x plugins stay untouched in their own folder.

- **Consequence**: every plugin is rebuilt and reinstalled for version 4; no 3.x plugin binary is ever loaded
- **Consequence**: the 3.x loader's step that copies plugins from the highest earlier version folder (`NINA.Plugin/PluginLoader.cs:278-286`) does not apply to version 4

### HD8: user data is copied and migrated; 3.x data stays untouched

On first start, version 4 copies 3.x user data into its own location and migrates the copy. It never modifies a 3.x file.

- **Scope**: profiles, dock layouts, application settings, the database and plugin settings
- **Not in scope**: sequences, templates and targets, which HD11 keeps compatible in place
- **Design**: [user-data-migration](../03-target-design/user-data-migration.md)

### HD9: Properties.Settings is replaced

The .NET user settings mechanism (`Properties.Settings`, `System.Configuration`) is replaced in the host and in the plugin contract by an explicit settings store.

- **Reason given by the owner**: the mechanism is hard to control, is not safe for concurrent use and is one thing that prevents plugins from loading concurrently
- **Design**: [settings-store](../03-target-design/settings-store.md)

## Data and files

### HD10: version 4 data lives in a versioned subfolder

Version 4 keeps its data in a versioned subfolder of the NINA application data folder: `%LOCALAPPDATA%\NINA\v4` on Windows. Profiles, settings, the database, the plugin folders and plugin-owned folders are below it.

- **Reason**: a 3.x start deletes the whole `PluginStaging` and `PluginDeletion` folders for all versions (`NINA.Plugin/PluginLoader.cs:198` and `:223`), so version 4 cannot share those folders with 3.x
- **Consequence**: the plugin folder of HD7 is `v4\Plugins\4.0.0`
- **History**: the owner first asked for a version-agnostic subfolder and then chose a versioned one

### HD11: sequences, templates and targets stay compatible with 3.x

Both versions use the same folders and the same file format for sequences, templates and targets. Version 4 opens 3.x files directly, and files saved by version 4 open in 3.x, as a best effort.

- **Consequence**: the stored format stays: type names, namespaces and the assembly name `NINA.Sequencer`
- **Consequence**: an instruction that exists only in version 4, or belongs to a plugin that is not installed, shows as an unknown entity in the other version, which the sequencer supports today
- **Consequence for unknown entities**: `UnknownSequenceItem`, `UnknownSequenceCondition`, `UnknownSequenceContainer` and `UnknownSequenceTrigger` must keep the stored content on save in both 3.x and version 4, because today they store only `base.Name = token` and overwrite unknown entities on save. The content gets new reference numbers when it is written, because the old ones collide; [unknown-entity-preservation](../03-target-design/unknown-entity-preservation.md) has the design (clarified on 2026-12-22)
- **Consequence**: a plugin keeps its assembly name and entity type names when it is rebuilt for version 4, or supplies an upgrader
- **Consequence**: the format cleanup that the analysis had listed as a candidate is dropped
- **Proof**: the file corpus makes a round trip through both versions
- **Differs from the recommendation**: the analysis proposed to copy and migrate these files

### HD12: the 3.x release branch receives fixes and small features

3.x is not frozen while version 4 is built.

- **Consequence**: every feature added to 3.x has to be added to the restructured version 4 code as well
- **Rule**: a feature merges into 3.x only together with its version 4 counterpart or a tracked item for it (accepted on 2026-12-22)
- **Differs from the recommendation**: the analysis proposed fixes only

## Structure

### HD13: a separate UI assembly is optional for plugins

A plugin may stay one Windows-only assembly, which works in the WPF application. A plugin that wants to load in a host without a UI ships a `net10.0` logic assembly and a separate UI assembly.

- **Consequence for single-assembly plugins**: a single-assembly Windows-only plugin needs no attribute; the loader inspects DLL metadata with `PEReader` and `MetadataReader` without loading the assembly and skips Windows-only assemblies on Linux
- **Consequence for two-assembly plugins**: the UI assembly declares its UI platform with the assembly attribute of HD26, and the plugin template uses the two-assembly shape by default
- **History**: aligned with HD26 on 2026-12-21 to pair metadata inspection for single-assembly plugins with the platform attribute for two-assembly UI assemblies

### HD14: assembly names

The headless part of `NINA.WPF.Base` is named `NINA.Application`. View assemblies use the suffix `.WPF` and operating-system code uses the suffix `.Windows`.

- **View assemblies**: `NINA.Core.WPF`, `NINA.Sequencer.WPF`, beside the existing `NINA.WPF.Base` and `NINA.CustomControlLibrary`
- **Still a working name**: `NINA.Core.Windows` for the Windows platform services, see [target-package-layout](../03-target-design/target-package-layout.md)
- **Clarified on 2026-12-22**: `NINA.Application` is created early, in roadmap entry V63, so that the frame pipeline is built in its final assembly; its content and its place in the reference order are unchanged

### HD15: icons are neutral vector path data

`ISequenceEntity.Icon` and `IDockableVM.ImageGeometry` expose the icon as path data in a NINA type. Any UI can draw it without a resource dictionary.

- **Consequence**: the 172 geometry resources, 169 of them in `NINA.WPF.Base/Resources/StaticResources/SVGDictionary.xaml`, are converted to data that a headless assembly can hold
- **Consequence**: a plugin ships its icons as data, not as a WPF resource
- **Design**: [neutral-value-types](../03-target-design/neutral-value-types.md) and [headless-sequencer](../03-target-design/headless-sequencer.md)
- **Differs from the recommendation**: the analysis proposed a resource key

### HD16: Windows drivers become core plugins

Each vendor driver family becomes a core plugin of its own, and ASCOM COM is one more. A core plugin is maintained with NINA, loaded through the plugin loader and discovered through `IEquipmentProvider`.

- **Distribution**: the installer bundles every core plugin; a newer version from the plugin repository replaces the bundled one
- **Start**: in the 3.x nightly cycle, as full plugin assemblies, see [core-driver-plugins-in-3x](../04-milestones/core-driver-plugins-in-3x.md)
- **Accepted cost**: public driver classes change their assembly within 3.x, which can break a 3.x plugin that references them
- **Consequence**: a vendor SDK update no longer needs a NINA release
- **Differs from the recommendation**: the analysis proposed one Windows driver package and providers only in 3.x

### HD17: a thin service registration layer lives above NINA.Plugin

Full headless service registration lives in a thin composition assembly above `NINA.Plugin` (working name `NINA.Composition`) rather than in `NINA.Application`. It exposes `AddNinaHeadlessServices` (working name) to register headless services, mediators, view models, sequencer services and the plugin loader. `NINA/Utility/IoCBindings.cs` calls it and adds WPF seam implementations, Windows platform services and shell views.

- **Reason**: `NINA/Utility/IoCBindings.cs` registers types from `NINA.Sequencer` and `NINA.Plugin` (`IMessageBroker`, `ISymbolBroker`, `ITemplateLinkResolver`, `ISequenceMediator`, `ISequenceNavigationVM` and `IPluginLoader`) that `NINA.Application` cannot reference without a circular dependency
- **Consequence for view models**: upward `NINA.Sequencer` references from `FlatWizardVM`, `SkyAtlasVM` and `FramingAssistantVM` are inverted or composed in `NINA.Composition`
- **Consequence for hosts**: the Linux simulated-sequence test and any future non-WPF host call the same registration method and supply seam defaults
- **Consequence for tests**: no second registration list is maintained in the headless test project, which closes the registration-drift risk HR12
- **History**: on 2026-12-20 the owner kept registrations in the executable, then moved them to `NINA.Application`; on 2026-12-21 the owner moved the thin composition assembly above `NINA.Plugin`
- **Clarified on 2026-12-22**: the project `NINA.Application` opens in V63, before the logic layer moves into it; the composition layer above `NINA.Plugin` is unchanged

## Plugins after 4.0

### HD18: plugin contracts are planned to be stable after 4.0, and a minor break is allowed

Plugin-facing contracts are designed with care before 4.0 and are meant to stay. They are not frozen: when a gap is found, a minor version may contain a small breaking change.

- **Owner's words**: the plan should not be this strict about plugin contracts; it should be well planned, but some minor breakage can always happen if gaps are found between minor versions
- **History**: the owner first chose "stable until 5.0" and relaxed it the same day
- **Proposed handling of a break**: it is deliberate, small and named in the release notes with the change a plugin has to make
- **Tooling**: a public API baseline per package shows every change to the public surface in review; it reports and does not forbid
### HD19: plugins ship their own third-party assemblies

A plugin may rely on the NINA packages and on the dependencies those packages declare publicly. It ships every other assembly itself.

- **Consequence**: the host can change or drop its internal dependencies without breaking a plugin

### HD20: no plugin gate and no port gates

Version 4 is released when its own gates hold, whatever the number of ported plugins. No real plugin port is required as a hard track or release gate in the documentation.

- **Nightly practice**: selected plugins (such as an image or detector plugin, an API or remote-control plugin and a sequencer plugin) are ported informally during the nightly phase to exercise contracts before release
- **API surface for remote plugins**: `NINA.Application` exposes public connection, lifecycle and sequence-control APIs so API and remote-control plugins do not reflect into private mediator `handler` fields
- **Consequence**: contract gaps found by plugin authors on preview packages or informal nightly ports are closed before 4.0, or in a minor version afterwards by an addition or a small break (HD18)
- **Differs from the recommendation**: the analysis proposed that the owner judge the ported set at release and that two real ports prove the guide
- **History**: confirmed on 2026-12-21; plugins are ported during the nightly phase and prove the contracts there, without an explicit gate

### HD21: a core plugin can be disabled, not uninstalled, and fails like any plugin

A user can disable a core plugin. A core plugin cannot be uninstalled. If one fails to load, the loader treats it like any other plugin that fails.

- **Reason given by the owner**: uninstalling complicates upgrades of the core NINA installation, and a core plugin should never fail to load
- **Established failure pattern**: an error notification, a log entry and a failed entry in the plugin list (`NINA.Plugin/PluginLoader.cs:420-436` and `:452-473`)
- **Core plugins only**: the disable switch does not apply to third-party plugins, which are uninstalled as today
- **Consequence**: disabling is new; the loader has no disabled state today
- **Consequence**: the bundled copy always stays in the installation; an update from the repository can be removed, which restores the bundled version

## Plugin views

The owner answered these 7 points on 2026-12-20. [plugin-ui-contributions](../03-target-design/plugin-ui-contributions.md) has the design and the measurements from [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md) behind them.

### HD22: the XAML surface is a contract with a baseline in CI

The resource keys, view slots and controls that plugins may use are listed, and CI compares the list with the build, like the public API baseline.

- **Start of the list**: everything the published plugins use today
- **Consequence**: renaming or removing a key, a slot or a control is a contract change and is named in the release notes (decision HD18)

### HD23: plugin XAML names assemblies as today

Plugin XAML keeps `clr-namespace` references with the assembly name. No common XAML namespace is introduced.

- **Consequence**: each plugin changes the assembly names in its XAML once for version 4
- **Consequence**: a type that moves between Windows-layer assemblies after 4.0 breaks the XAML that names it, so the assembly of each type on the list of HD22 is settled before 4.0, and the baseline records it
- **Differs from the recommendation**: the analysis proposed one namespace declared with `XmlnsDefinition`

### HD24: a plugin key that equals a NINA key is logged

A plugin dictionary that defines a key of the published set loads as today. The log names the plugin and the key.

- **Consequence**: a plugin can still replace a NINA resource, on purpose or not, and the cause can be found

### HD25: plugin dictionaries stay in the application-wide resources

Plugin dictionaries are merged into one application-wide set, as today. There is no scope per plugin.

- **Consequence**: template lookup by key and plugins that share resources keep working

### HD26: a UI assembly declares its platform with an attribute

A UI assembly of a two-assembly plugin has an assembly-level attribute that names its UI platform, and a host loads the UI assemblies for its own platform. Single-assembly Windows-only plugins need no attribute: the loader inspects DLL metadata with `PEReader` and `MetadataReader` without loading the assembly to skip Windows-only assemblies on Linux (decision HD13).

- **Consequence**: no rule about file names; the platform attribute identifies UI assemblies in two-assembly plugins while metadata inspection skips single-assembly Windows-only plugins off Windows
- **Consequence for load contexts**: a UI assembly loads into the same `PluginAssemblyLoadContext` as its logic assembly so runtime `Type` identity matches for WPF `DataTemplate` `DataType` lookup
- **Open detail**: the name of the attribute and of the Windows platform value
- **History**: aligned with HD13 on 2026-12-21 to remove the earlier rule that forbade reading assembly metadata

### HD27: no description contract and no rule for logic in views

Version 4.0 defines no contract from which a host could generate a view, and the guide for plugin authors sets no rule that keeps logic out of converters and XAML validation rules.

- **Consequence**: on a UI platform a plugin has no views for, the plugin runs without a view and offers no editor
- **Consequence**: a later platform means that plugin authors write its views and move logic out of their WPF views at that time
- **Differs from the recommendation**: the analysis proposed the rule from 4.0 on and the contract later

### HD28: a device view comes from a view slot only

The views for vendor devices move into the core plugins and register under the device slots. The tests for device classes in the 5 device selectors are removed.

- **Consequence**: core plugins and third-party plugins use one mechanism
- **Consequence**: the views of the drivers that stay in NINA register under the same slots

## Runtime dependencies and portability

The owner added 3 decisions on 2026-12-20 to settle the database provider, architecture-neutral native loading and compressed image decoding.

### HD29: Microsoft.Data.Sqlite replaces Entity Framework 6 and System.Data.SQLite

`NINADbContext` moves from Entity Framework 6 with `System.Data.SQLite` to `Microsoft.Data.Sqlite` (MIT-licensed, portable across Windows, Linux and macOS on `x64` and `arm64` via `SQLitePCLRaw.bundle_e_sqlite3`).

- **Consequence**: the 9 tables and 15 SQL migration scripts under `NINA/Database` run directly on `Microsoft.Data.Sqlite` without Entity Framework 6
- **Consequence for astrometry**: `NINA.Astrometry/DatabaseInteraction.cs` rewrites its Entity Framework 6 LINQ queries to `Microsoft.Data.Sqlite` and removes public `NINADbContext GetContext()` (`NINA.Astrometry/DatabaseInteraction.cs:49`), documented in [what-changes-for-plugin-authors](../03-target-design/what-changes-for-plugin-authors.md)
- **Consequence**: SQLite native binaries arrive through the NuGet package rather than a custom native build
- **Consequence**: the H0 database spike verifies the migrated schema and catalog queries on Linux rather than testing Entity Framework 6

### HD30: native library resolution and build scripts are architecture-neutral

32-bit `x86` support is dropped, and paths, resolvers and native build scripts do not hardcode `x64`. The `NativeLibrary` loader resolves under `External/<rid>/<folder>` using a portable runtime identifier (`win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-arm64`) mapped from `OperatingSystem.Is*()` and `RuntimeInformation.ProcessArchitecture`.

- **Consequence for RID resolution**: the resolver does not use raw `RuntimeInformation.RuntimeIdentifier`, because Linux returns distro-specific values such as `ubuntu.24.04-x64`
- **Consequence for plugins**: `PluginAssemblyLoadContext` overrides `LoadUnmanagedDll` and hooks `ResolvingUnmanagedDll` so updated core plugins resolve native DLLs from their own plugin folder rather than `AppDomain.CurrentDomain.BaseDirectory`
- **Consequence**: build scripts for SOFA, NOVAS, CFITSIO and LibRaw take the target architecture as a parameter so `arm64` works without loader rewrites once binaries exist
- **CI scope**: CI still gates on `linux-x64` (HD2); `arm64` binaries and CI runners are not required for version 4.0

### HD31: Magick.NET-Q16 handles headless compressed images and TIFF I/O

Headless image decoding, encoding, resizing and mosaic compositing in `NINA.Image` and `NINA.Application` use `Magick.NET-Q16` (Apache 2.0, actively maintained, shipping native `x64` and `arm64` NuGet assets for Windows, Linux and macOS).

- **Scope**: covers 16-bit grayscale TIFF read and write (Uncompressed, LZW and ZIP compression with `ImageDescription` and `Title` FITS header tags), 16-bit PNG, JPEG, GIF and `SkySurvey` JPEG encoding, resizing and mosaic compositing
- **Star annotations**: on-screen star annotations stay UI viewport overlays (image pipeline milestone `M5`), with `Magick.NET` available only if a headless export or plugin explicitly requests pixel-rasterized annotations
- **Excluded**: GPL-licensed packages and split-license packages such as ImageSharp v3
- **History**: revised on 2026-12-21 from `StbImageSharp` (with `SkiaSharp` fallback) to `Magick.NET-Q16`

## Contracts and formats settled after the audit

Three decisions of 2026-12-21 answer proposals from the audit of the plans.

### HD32: the supported plugin types are a named list

Every public type of a plugin package is either supported or marked as unsupported. The API baseline records the group, and an analyzer warns a plugin author who uses an unsupported type.

- **Purpose**: the list says what NINA promises to keep. It is not a barrier: a plugin can still reach any type by reflection, at its own risk
- **Consequence**: a change to an unsupported type is not a contract break under HD18
- **Consequence**: a plugin that needs reflection shows a gap in the contracts, and the gap is closed by adding to the list
- **Design**: [plugin-contract-surface](../03-target-design/plugin-contract-surface.md)

### HD33: contracts are prepared for more than one device of a kind

Every device contract and every device event names the device it belongs to. Version 4.0 keeps one active device per kind.

- **Consequence**: support for a second device of a kind is a later addition and not a break for device plugins
- **Not included in 4.0**: choosing, storing or using 2 devices of one kind; the profile and the sequence files keep one device per kind
- **Design**: [device-model](../03-target-design/device-model.md)

### HD34: profiles keep the data contract XML format

Version 4 stores profiles in the same XML format as 3.x.

- **Reason**: the format works, and a new one would add a migration for every profile and every plugin that stores values in one
- **Consequence**: the migration copies a profile and changes only the values that need it, such as paths and colors, see [user-data-migration](../03-target-design/user-data-migration.md)

### HD35: the clock of version 4 is TimeProvider

Code takes the time of day, waits and timers from `TimeProvider` of .NET. `ICustomDateTime` and `SystemDateTime` are removed (proposal OP9).

- **Reason**: the simulated night with failures (CD27) has to run in minutes, and `ICustomDateTime` covers the time of day only
- **Accepted cost**: 12 published plugins reference `ICustomDateTime` and change it in their rebuild
- **Design**: [replaceable-clock](../03-target-design/replaceable-clock.md)

### HD36: a core plugin updates only from the NINA plugin repository

The plugin manager offers and installs an update of a core plugin only from the NINA plugin repository, with a SHA256 checksum. The check happens at installation and not at each start (proposal OP10).

- **Not affected**: every other plugin installs from any repository, as today
- **Design**: [equipment-driver-packaging](../03-target-design/equipment-driver-packaging.md)

### HD37: version 4 upgrades a 3.x installation like any earlier version

Version 4 keeps the installer identity and the update channels of 3.x. The update check offers it, and the installation replaces 3.x, as every earlier upgrade did.

- **Differs from the recommendation**: proposal OP11 asked for an installer and update channels of its own beside 3.x
- **Unchanged**: HD8 and HD10. Version 4 keeps its data in `v4` and leaves the 3.x data as it was, so that a user can go back to 3.x
- **Consequence**: a normal installation has 3.x or version 4, not both
- **Consequence**: a 3.x nightly user gets the first version 4 nightly as an update, so none is published before the migration works (roadmap entry V65)
- **Consequence**: plugins without a version 4 build are missing after the upgrade; the release notes in the update window and the first start say so
- **Design**: [upgrade-from-3x](../03-target-design/upgrade-from-3x.md)

## Decisions inherited from the image pipeline vault

The image pipeline [decision-log](../../image-pipeline/03-decisions/decision-log.md) binds this plan in 3 ways. Its decisions D20 to D23 are the same owner decisions as HD5 to HD8:

- **`NINA.PixelCore`** (D4, D5, D8, D9): a public `net10.0` library with its own types; the first package inside the headless boundary
- **Bitmap-free contracts** (D7, D21): version 4 removes every image contract member that needs WPF, GDI+ or Accord types, which is what makes `NINA.Image` headless
- **No NINA v1 detector** (D24): version 4 ships without it and without the `Accord.Imaging` fork

## What is still open

No proposal waits for the owner. The answers are in [proposals-for-the-owner](../../proposals-for-the-owner.md). Technical choices that depend on a spike or belong to a milestone are in [headless-open-questions](../05-open-items/headless-open-questions.md).

## How to change a decision

Edit this page first, then the notes that cite the decision. A proposal becomes a decision only when the project owner says so.
