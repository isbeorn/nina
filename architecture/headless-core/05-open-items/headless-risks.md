---
title: Risks of the headless core plan and how each is limited
tags:
  - open-items
  - risks
area: open-items
status: active
contentType: Reference
---

# Risks of the headless core plan and how each is limited

Fifteen active risks are tracked. The largest are not technical: a long-running line that starts without plugins, and a plan that grows because everything may change. Four risks follow from decisions in which the owner chose differently from the analysis; they are accepted costs, and each names what still limits it.

## Risks from the strategy

These 4 risks come from building version 4 as a long-running line that breaks interfaces.

### HR1: version 4 has no plugins for a long time

Every plugin must be rebuilt, and nightly testers depend on plugins for real imaging sessions. A line that few people can use gets little testing.

- **Limit**: preview packages per layer from H1, see [headless-roadmap](../04-milestones/headless-roadmap.md), and a guide generated from the API difference
- **Limit**: the 3.x data stays untouched and sequence files are shared, so a tester can return to 3.x for imaging nights (decision HD37); a second machine or the release channel avoids the change
- **Limit**: the core driver plugins are ported with the line, so every camera works from the first nightly
- **Accepted**: no plugin gate holds the release (decision HD20)

### HR2: the line grows without limit

Freedom to break invites further cleanups, and each one delays the release.

- **Limit**: the 3 conditions for taking a candidate in [cleanup-candidates](../03-target-design/cleanup-candidates.md)
- **Limit**: the headless gates in [h8-release-gate](../04-milestones/h8-release-gate.md) define done; a cleanup that is not needed for a gate waits

### HR3: migration loses or damages user data

A profile that migrates wrongly costs a user an imaging night or a configuration built over years.

- **Limit**: 3.x data is never modified, so the worst case is a retry (decision HD8)
- **Limit**: the corpus of real files, extended with every report, see [user-data-migration](../03-target-design/user-data-migration.md)
- **Limit**: validation by loading before the migrated data is put in place

### HR4: the two lines diverge

3.x receives fixes and small features while version 4 is built (decision HD12). A change made on 3.x can be missed on version 4, where the file has moved or changed.

- **Limit**: the rule of decision HD12 that a change merges into 3.x together with its version 4 counterpart or a tracked item
- **Accepted cost**: every 3.x feature is built twice

## Technical risks

These 5 risks come from the conversion itself.

### HR5: a Windows dependency is found late

A package or a driver can depend on Windows in a way a text search does not show.

- **Limit**: the spikes in [h0-guardrails-fixtures-and-spikes](../04-milestones/h0-guardrails-fixtures-and-spikes.md) test the known candidates: the database provider, MEF, the ASCOM packages, serial ports
- **Limit**: the target framework and the analyzers report each case when a project converts

### HR6: native libraries for Linux become a maintenance burden

SOFA, NOVAS, CFITSIO and LibRaw need `linux-x64` builds that match the Windows ones; SQLite is handled by `Microsoft.Data.Sqlite` NuGet native assets (decision HD29).

- **Limit**: architecture-parameterized build scripts in the repository ready for `x64` and `arm64` (decision HD30), with reference tests on both systems
- **Limit**: only the libraries on the path of the Linux gate are built, see [platform-services-and-native-libraries](../03-target-design/platform-services-and-native-libraries.md)

### HR7: behavior differs between systems at run time

Case-sensitive file names, path separators, culture and time zone handling pass every compile-time check.

- **Limit**: the headless suite runs on both systems on every pull request
- **Limit**: targeted tests listed in [enforcement-and-linux-ci](../03-target-design/enforcement-and-linux-ci.md)

### HR8: the WPF application regresses

Seams and explicit notifications replace mechanisms the UI relied on implicitly: explicit `[NotifyCanExecuteChangedFor]` and `NotifyCanExecuteChanged()` wiring (decision CD10), the synchronization context and resource lookup.

- **Limit**: WPF implementations of the seams reproduce today's behavior; the Windows test suite stays in place
- **Limit**: nightly builds expose regressions early; the failure mode is visible, such as a button that stays disabled
- **Limit**: the UI smoke suite of [ui-smoke-tests](../03-target-design/ui-smoke-tests.md) runs the main flows of the application on every build from 3.3 on, and the same flows on version 4

### HR9: this plan and the image pipeline plan collide

Both rework `NINA.Image` and the imaging view models.

- **Limit**: one shared order in [version-4-strategy](../../version-4-strategy.md); H3 follows the image contracts
- **Limit**: no long-lived branch per plan; both work on the version 4 line

## Risks for adoption

### HR10: plugin authors do not ship a headless assembly

The two-assembly shape is optional (decision HD13) and more work for an author, and most users run the WPF application.

- **Limit**: the plugin template shows the shape, and NINA's own entities and core plugins are the worked example
- **Consequence if it happens**: a headless host runs built-in entities and the plugins that chose to support it

### HR11: test coverage drops when the suite divides

A test that moves or is rewritten can lose cases.

- **Limit**: the number of tests per project is reported before and after each milestone
- **Limit**: a test moves together with its class and is not rewritten in the same change

## Risks accepted with a decision

### HR13: a version 4 change breaks sequence files for 3.x without notice

Sequence, template and target files are shared by both versions (decision HD11). A renamed property or type in version 4 still loads there and fails in 3.x.

- **Limit**: the round-trip test through a 3.x build for every corpus file, on every pull request that touches an entity
- **Limit**: "best effort" has a defined edge in [user-data-migration](../03-target-design/user-data-migration.md); instructions that exist only in version 4 show as unknown in 3.x
- **Cost**: entity classes cannot be cleaned up in ways that change stored names

### HR14: core plugins on 3.x break plugins or drivers

Driver classes change assembly within 3.x (decision HD16), and a driver family now depends on a plugin load.

- **Effect**: a 3.x plugin that references a vendor class stops loading until rebuilt; 4 published plugins reference a vendor class today: Lens AF (`EDCamera`, `NikonCamera`, `EDSDKLib`), ASA Tools (`EDSDKLib`), InfluxDB Exporter (`QHYCamera`) and SkyFlats (a Pegasus Astro type), see [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md)
- **Limit**: the hardware pass per vendor family; a failed load is reported like any plugin failure (decision HD21), see [core-driver-plugins-in-3x](../04-milestones/core-driver-plugins-in-3x.md)
- **Benefit that offsets it**: the mechanism is proven on real hardware before the version 4 line opens

### HR15: a contract gap is found after 4.0

No formal plugin gate blocks the release (decision HD20), so a gap can show late.

- **Effect**: the gap is closed in a minor version, by an addition or by a small break (decision HD18); a break costs every affected plugin author a new build
- **Limit**: preview packages early; the core plugins and NINA's own entities exercise the device, sequence and settings contracts
- **Limit**: selected plugins (including an image or detector plugin and an API or remote-control plugin) are ported informally during the nightly phase to surface gaps before release
- **Limit**: the API baseline makes each break a visible, reviewed change
- **Not covered**: contracts used only by plugins not ported during the nightly phase

### HR16: plugin views stay bound to WPF and to assembly names

Plugin XAML names the assembly of each NINA type (decision HD23), and version 4.0 sets no rule that keeps logic out of views and defines no description for a generated view (decision HD27).

- **Effect**: a type that moves between Windows-layer assemblies after 4.0 breaks the XAML of every plugin that names it; 68 published plugins name `NINA.Sequencer` and 56 name `NINA.Core` today
- **Effect**: a later UI platform starts without any plugin view, and logic that sits in converters or XAML validation rules has to move first; 40 published plugins ship 199 converters
- **Limit**: the XAML baseline records the assembly of each type, so a move is a visible contract change (decision HD22)
- **Limit**: the assembly of each XAML-facing type is chosen before 4.0, see [plugin-ui-contributions](../03-target-design/plugin-ui-contributions.md)
- **Not covered**: the cost of a second UI platform for plugin authors; decision HD4 plans no such platform

## Risks that were retired

The version 4 decisions removed 3 risks that an earlier draft of this plan held:

- **HR12: duplicate headless service registrations**: revised decision HD17 places `AddNinaHeadlessServices` (working name) in `NINA.Composition` above `NINA.Plugin`, shared by `NINA/Utility/IoCBindings.cs` and the Linux simulated-sequence test
- **Stranded plugins after a removal release**: no 3.x plugin binary is loaded, so none can break at run time
- **A compatibility layer that never goes away**: no such layer is built
