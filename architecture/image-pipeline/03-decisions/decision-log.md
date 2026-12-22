---
title: Decisions taken for the image pipeline redesign
tags:
  - decisions
  - adr
area: decisions
status: active
contentType: Reference
---

# Decisions taken for the image pipeline redesign

Twenty-nine decisions are recorded: 26 are in force and 3 are superseded. D20 to D24, taken on 2026-12-20, move the redesign to the version 4 line and replace the staged deprecation with direct replacement. They supersede D1, D11 and D13 and change D2, D6, D7, D14 and D17. D25 to D29, taken later the same day, settle frame pooling, 3 contract shapes and the detector contract name, the pixel core version and the shared rules of the version 4 line; they change D10, D22 and D23. Smaller open points are in [open-questions](../06-open-items/open-questions.md).

## Status of every decision

The table shows what is in force. Each entry below says what changed and what remains:

| Decision | Subject | Status |
| --- | --- | --- |
| D1 | Evolve behind the existing contracts | Superseded by D21 |
| D2 | New contracts at three points | Changed by D21: widened to every pipeline contract |
| D3 | The host stops calling `Accord.Imaging` | Stands; the exception for NINA v1 ends with D24 |
| D4 | Platform-neutral core assembly | Stands |
| D5 | Public pixel core with 4 quality goals | Stands |
| D6 | NINA v1 is not ported | Changed by D24: v1 is removed, not kept as a legacy detector |
| D7 | No WPF, GDI+ or Accord types in pipeline contracts | Goal stands; process superseded by D21 |
| D8 | The name `NINA.PixelCore` | Stands |
| D9 | The pixel core owns its types | Stands; fewer adapters are needed |
| D10 | Pixel core API stable from its first stable release | Stands; that release is version 4.0, and D28 sets the version rule |
| D11 | Lazy bitmaps during the transition | Superseded by D21 |
| D12 | The forced collection is removed | Stands; the gate has one configuration |
| D13 | Deprecation window of one stable release | Superseded by D21 |
| D14 | Scope of the detector switch | Changed by D23 and D24: a migration step, no legacy option |
| D15 | v2 validated on real data | Stands; D24 makes it a release gate |
| D16 | The v2 branch is source material | Stands; the fingerprints change their role |
| D17 | Viewport panel | Changed by D21 in one point: `IImageControlVM.Image` is removed |
| D18 | `ImageSaved` queues with a hard limit | Stands |
| D19 | `ImageSaveMediatorX86` is removed | Stands; deleted in 3.x prework (P01) as dead-code cleanup |
| D20 | The redesign happens on the version 4 line | Stands; D29 adds 3.x small features, and P01 and HD16 run as 3.x prework |
| D21 | Direct replacement of plugin-facing contracts | Stands; D29 sets the stability rule from version 4.0 on |
| D22 | Plugin folder `4.0.0`, empty start | Changed by D29 in one point: the folder's location |
| D23 | User data is copied and migrated | Changed by D29: sequences, templates and targets stay in place |
| D24 | No NINA v1, no fork, no rendered-bitmap detector contract | Stands; D27 names the successor contract |
| D25 | Frame buffers are pooled and leased from version 4.0 | In force |
| D26 | Three contract shapes | In force |
| D27 | The detector contract gets a new name | In force; the name is proposed |
| D28 | The pixel core has NINA's version | In force |
| D29 | Shared rules of the version 4 line | In force |

## Version 4 direction

The project owner took D20 to D24 on 2026-12-20. They apply to this redesign and to the headless plan in [00-Headless-Index](../../headless-core/00-Headless-Index.md); the shared strategy is in [version-4-strategy](../../version-4-strategy.md).

### D20: the redesign happens on the version 4 line

Version 4 is a long-running major line. All pipeline redesign and contract replacement from this vault happens there, and no redesign contract change ships on 3.x.

- **Branching**: once the current 3.x nightly is released as stable, 3.x lives on a separate release branch and `develop` becomes version 4
- **Until then**: prework such as these architecture notes lives on a feature branch
- **3.x prework exceptions**: the reference data, benchmarks, tools and lists of `M0` (P06, P10 and P11 in [v3-prework](../../roadmap/v3-prework.md)), which change no contract, dead-code cleanup of `ImageSaveMediatorX86` (D19, roadmap entry P01 in [v3-prework](../../roadmap/v3-prework.md)) and the core driver plugin move (HD16 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md)) run on 3.x before the branch split
- **Consequence**: 3.x keeps its pipeline, its contracts and its detector as they are

### D21: version 4 replaces plugin-facing contracts directly

Version 4 does not keep plugin-facing interfaces backwards compatible. A contract that follows a bad or outdated pattern is replaced or removed in the change that introduces its successor.

- **No staged deprecation**: no `[Obsolete]` period, no report of obsolete members at plugin load, no lazy-bitmap measure and no raise of the plugin minimum version as a mechanism
- **No compatibility adapters**: no code exists only to keep an old contract alive
- **Replacements are designed freely**: an interface can change as a whole; member-by-member additions next to old members are not required
- **Supersedes**: D1, D11 and D13, and the process part of D7

### D22: the plugin folder is 4.0.0 and version 4 starts without plugins

**Changed by D29 in one point.** Version 4 reads plugins from the versioned folder `4.0.0`. The folder name comes from the plugin minimum application version (`NINA.Plugin/Constants.cs:26`).

- **Location**: this entry first named `%LOCALAPPDATA%\NINA\Plugins` as the parent. Under D29 the folder is `%LOCALAPPDATA%\NINA\v4\Plugins\4.0.0`
- **Empty start**: a first start of version 4 has no plugins installed
- **3.x plugins stay**: the 3.x folder is not read, moved or changed
- **Every plugin is rebuilt**: a plugin runs on version 4 only after its author builds it against the version 4 packages

### D23: user data is copied and migrated; 3.x files are never modified

**Changed by D29 in its scope.** Profiles, settings, the database and plugin settings keep a clean, tested migration. On first start, version 4 copies the 3.x data into its own location and migrates the copy.

- **Before D29**: sequences, templates and targets were part of the copy. Under D29 they stay in their folders and keep one format that both versions read
- **Consequence**: a failed migration loses nothing, and a user can go back to 3.x with the data from before. Version 4 replaces the 3.x installation (decision HD37 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md))
- **Scope in this vault**: the detector selection and detector settings in profiles, see [m8-version-4-release-gates](../05-milestones/m8-version-4-release-gates.md)
- **Owned elsewhere**: the migration as a whole and the replacement of `Properties.Settings` are described in [version-4-strategy](../../version-4-strategy.md) and [00-Headless-Index](../../headless-core/00-Headless-Index.md)

### D24: version 4 ships without NINA v1, the Accord.Imaging fork and the rendered-bitmap detector contract

NINA v2 is the only built-in star detector in version 4. Three things are deleted on the version 4 line, each as soon as its replacement exists:

- **NINA v1**: when NINA v2 runs in the pixel core, see [m2-star-detection-in-the-pixel-core](../05-milestones/m2-star-detection-in-the-pixel-core.md)
- **The rendered-bitmap detector contract**: `IStarDetection.Detect(IRenderedImage, PixelFormat, ...)`, replaced by one frame-based contract in the same milestone
- **The in-repo `Accord.Imaging` fork**: when its last caller is replaced, see [m7-accord-imaging-fork-removal](../05-milestones/m7-accord-imaging-fork-removal.md)

Two consequences follow:

- **Release gate**: the validation of v2 on real data (D15) gates the version 4 release
- **Comparison**: NINA v1 stays available in 3.x, and 3.x supplies v1 results for comparison

Headless TIFF, PNG, JPEG and GIF codecs and optional off-screen pixel rasterization use `Magick.NET-Q16` per revised decision HD31 (2026-12-21) in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md), while on-screen star annotations render as UI viewport overlays (`M5`).

## Second round on 2026-12-20

The project owner took D25 to D29 on 2026-12-20, after going through the open proposals of both vaults. D29 records decisions that the headless plan numbers HD10 to HD12 and HD18 to HD20 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md).

### D25: frame buffers are pooled and leased from version 4.0

A buffer pool and leases on frames are part of version 4.0. A frame's samples are valid while a handler runs; a consumer that needs them longer takes a lease or copies.

- **Replaces a proposal**: the earlier design adopted the lifetime rule and left pooling until a capture showed the gain
- **Rejected alternative**: frames that a consumer may hold without limit, as in 3.x, which rules out reuse
- **Consequence**: the pool and lease types are pixel core API and part of the review in [m1-pixel-core-assembly-and-primitives](../05-milestones/m1-pixel-core-assembly-and-primitives.md); the pipeline and the driver paths use them from [m4-frame-pipeline-and-save-decoupling](../05-milestones/m4-frame-pipeline-and-save-decoupling.md)
- **Consequence**: a lifetime mistake in a plugin is a real risk; [memory-and-buffer-ownership](../04-target-design/memory-and-buffer-ownership.md) defines what each mistake leads to, and [risks](../06-open-items/risks.md) tracks it

### D26: three contract shapes are accepted

The owner accepted 3 shapes that the version 4 rework had proposed:

- **`IRenderedImage` leaves without a successor type**: rendering is a pixel core operation, and no object stores a full-resolution image, see [m6-event-fan-out-and-neutral-contracts](../05-milestones/m6-event-fan-out-and-neutral-contracts.md)
- **Prepare returns the analyzed frame**: a save request takes the frame and its options and no prepare task, see [frame-pipeline-orchestration](../04-target-design/frame-pipeline-orchestration.md)
- **`SetImage` takes a core image buffer**: on the imaging contracts, in place of a `BitmapSource`, see [m5-display-proxy-and-ui-thread](../05-milestones/m5-display-proxy-and-ui-thread.md)

Member names and parameter lists are still settled in the milestone that builds each shape.

### D27: the frame-based detector contract gets a new name

The one detector contract of version 4 does not keep the name `IStarDetection`.

- **Reason given with the decision**: source code of a 3.x detector plugin then fails with a missing type, which is a clearer error than a changed signature
- **Name**: not decided. This vault uses the proposed name `IFrameStarDetector`; the API review in `M1` can change it
- **Consequence**: the detector selection in a profile is stored under the contract's type name (`NINA/Utility/PluggableBehaviorSelector.cs:43`), so the migration step in [m8-version-4-release-gates](../05-milestones/m8-version-4-release-gates.md) rewrites that key

### D28: the pixel core has the same version as NINA

`NINA.PixelCore` is packed by the release workflow with the application version, like every other NINA package.

- **Rejected alternative**: an own semantic version with its own release step
- **Consequence**: the pixel core follows the rule for plugin contracts in D29: planned to be stable after version 4.0, with a small break in a minor version where a gap is found
- **Touches**: D10, which stays in force

### D29: the shared rules of the version 4 line apply to this redesign

Six decisions from the headless plan bind this vault. Each is recorded there with its full text:

| Headless decision | Rule | What it changes here |
| --- | --- | --- |
| HD10 | Version 4 data lives in the versioned subfolder `%LOCALAPPDATA%\NINA\v4`; plugins are in `v4\Plugins\4.0.0` | The location in D22 |
| HD11 | Sequences, templates and targets stay compatible with 3.x in both directions, best effort: same folders, same format, no copy and no conversion | The scope of D23 |
| HD12 | The 3.x release branch receives fixes and small features | D20: 3.x is not frozen, and such changes are carried into version 4 |
| HD18 | Plugin-facing contracts are planned to be stable after version 4.0; a minor version may contain a small, deliberate break where a gap is found; a public API baseline makes each change visible. The owner first chose "stable until 5.0" and relaxed it the same day | The rules after version 4.0 in [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md) |
| HD19 | A plugin ships every third-party assembly it uses beyond the NINA packages and their publicly declared dependencies | The Accord guidance in [accord-removal-stages](../04-target-design/accord-removal-stages.md) |
| HD20 | No plugin gate for the release and no port evidence gates | The port deliverable and its gate leave [m8-version-4-release-gates](../05-milestones/m8-version-4-release-gates.md) |

Two findings in the 3.x plugin loader are the reason for HD10:

- **3.x deletes shared folders at start**: the whole `PluginStaging` and `PluginDeletion` base folders, for every version (`NINA.Plugin/PluginLoader.cs:198` and `:223`)
- **3.x copies plugins forward**: when the folder for its own version is missing, the loader copies the plugins of the highest earlier version folder into it (`PluginLoader.cs:278-286`); version 4 must not do that, because it starts without plugins (D22)

No deprecation mechanism returns with HD18: a member that has to change after version 4.0 changes in a minor version and is named in the release notes. D21 still holds for everything that changes between 3.x and version 4.0.

One later headless decision also shapes this vault: HD31 (revised on 2026-12-21 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md)) adopts `Magick.NET-Q16` for headless TIFF, PNG, JPEG and GIF codecs and optional pixel rasterization, while on-screen star annotations render as UI viewport overlays in [m5-display-proxy-and-ui-thread](../05-milestones/m5-display-proxy-and-ui-thread.md).

## Direction

The project owner accepted D1 to D7 on 2026-12-19 and D8 to D19 on 2026-12-20, before the version 4 direction.

### D1: evolve behind the existing contracts during the transition

**Superseded by D21.** The decision kept every existing plugin contract working and replaced the implementation behind it, with new contracts only where an existing one could not express the improvement.

- **What remains**: nothing as a rule. The measured costs and the 4 structural causes that motivated it are unchanged

### D2: new contracts at three points

**Changed by D21.** Three places were to receive new contracts because the existing ones block the design there:

- **Detector input**: a detector accepts linear frame data instead of a rendered image
- **Save event payload**: a preview-sized image
- **Pixel depth**: a frame abstraction that represents more than 16 bits per sample

Under D21 these three are part of a full replacement: every pipeline contract that needs a WPF, GDI+ or Accord type gets a neutral successor, and the preview replaces the full bitmap instead of standing next to it. [events-and-plugin-fan-out](../04-target-design/events-and-plugin-fan-out.md) and [pixel-core](../04-target-design/pixel-core.md) define the contracts.

### D3: the host stops calling Accord.Imaging

NINA's own image processing no longer calls the `Accord.Imaging` fork once the redesign completes.

- **Scope**: the 6 imaging areas in [accord-usage-inventory](../02-current-state/accord-usage-inventory.md)
- **Later stage**: the math and statistics packages
- **Reason**: the upstream project is archived
- **Updated by D24**: D6 had exempted the NINA v1 detector until a removal release. That exception ends when v1 is deleted in M2, and the fork is deleted in M7, see [accord-removal-stages](../04-target-design/accord-removal-stages.md)

### D4: pixel work moves into a platform-neutral core assembly

A new assembly targets plain `net10.0` and references no WPF, no `System.Drawing`, no Accord and no `NINA.Core`. The compiler enforces the boundary.

- **Not in the first step**: file formats, because they depend on `ImageMetaData`
- **Reason**: a foundation for a cross-platform library, tests without a UI thread and no path for a bitmap to re-enter analysis

## The pixel core

### D5: the pixel core is a public library from its first release

The pixel core ships with a public API from the first release that contains it. The owner set 4 quality goals for it:

- **Structure**: a library with a deliberate module layout, usable without the rest of NINA
- **No Windows dependency**: as in D4
- **Minimal allocation**: no per-call heap allocation for frame-sized data on the steady-state path
- **Speed**: current best-practice algorithms and vectorized kernels, measured by benchmarks

The decision has 2 consequences:

- **API review**: the API needs a design review before the first stable release
- **No Accord compatibility**: the primitives are verified against analytical results and reference implementations within stated tolerances. They do not reproduce Accord's rounding, border handling or operation order

### D8: the library is named NINA.PixelCore

`NINA.PixelCore` is the assembly name, the NuGet package name and the root namespace.

### D9: the pixel core owns its types; NINA.Image adapts

The pixel core defines its own frame, layout, buffer, point and rectangle types. No existing type moves into the core, and no type forwarder is used.

- **Reason**: a library that stands alone has no `NINA.Core.Enum` or `NINA.Image.*` namespaces inside it
- **Updated by D21**: version 4 contracts use the core's types in their signatures, so mapping code is needed only where a version 4 contract deliberately keeps a NINA type, such as `SensorType` in image metadata
- **Cost**: one layout enum exists twice for as long as `SensorType` stays in metadata

### D10: the pixel core API is stable from its first stable release

The API is not marked with `ExperimentalAttribute`. The nightly release channel is the experimentation period: the API can change between nightly builds until the first stable release that contains it.

- **Updated by D20**: that release is version 4.0. The experimentation period is the whole version 4 nightly period, not one nightly cycle
- **From then on**: the library has its own API baseline
- **Updated by D28 and D29**: the package has NINA's version; after version 4.0 the API is planned to stay, and a small break in a minor version is possible where a gap is found

## Star detection

### D6: NINA v1 is not ported

**Changed by D24.** No array-native port of the NINA v1 detector is written. A linear-data detector, NINA v2, is built in the pixel core.

- **Reason**: an exact v1 port is code written to be deleted, and it would bind the core to Accord's exact output
- **Before D24**: v1 stayed on the Accord fork as a selectable legacy detector, v2 became the default within a deprecation window and v1 left in a removal release
- **Now**: v1 is deleted on the version 4 line once v2 runs in the pixel core. Version 4 has one built-in detector
- **What remains of the 84 fingerprints**: they no longer guard v1's input, because v1 does not run on version 4. They are comparison data for the validation of v2

### D16: the v2 branch is source material, not a constraint

`experiments/star-detection-v2` is used where it helps and is not adopted as a unit. The detector in the pixel core is designed to the goals in D5.

- **Taken from the branch**: the 84 v1 fingerprints as comparison data, the benchmark workloads and corpus manifests, the algorithm and its tests as a starting point
- **Not binding**: the branch's file layout, its interface shapes, its release checklist wording and the requirement that its tests pass unchanged
- **Consequence**: the branch does not need to merge as a whole, and [m2-star-detection-in-the-pixel-core](../05-milestones/m2-star-detection-in-the-pixel-core.md) builds the detector in the core directly

### D14: profiles on the built-in detector move to NINA v2

**Changed by D23 and D24.** Every profile that uses the built-in NINA v1 moves to v2, and the user sees a one-time notice that HFR values change.

- **Before**: the move was a default switch in a 3.x release, and v1 stayed selectable as a legacy detector until a removal release
- **Now**: the move is a step of the user data migration into version 4 (D23). No legacy option exists
- **Unchanged**: the one-time notice, and that a profile with a plugin detector keeps its selection

### D15: v2 is validated on real data from the owner and from nightly testers

The owner records a first set of labeled frames and focus sweeps on their own equipment. Nightly testers add coverage once v2 is available to them.

- **Color accuracy**: the difference on synthetic CFA frames (3.00% median HFR error against 2.66% for v1) is not a gate by itself. Recorded focus sweeps from real one-shot-color cameras decide
- **Updated by D24**: the validation is a release gate of version 4. The v1 side of each comparison comes from 3.x

## Contracts and plugins

### D7: pipeline contracts use no WPF, GDI+ or Accord types

**Process superseded by D21; goal stands.** Contract members whose signatures need `BitmapSource`, `System.Drawing` types or Accord types are replaced by contracts that use pixel core and base class library types only.

- **Goal**: the pipeline's contracts follow the same pattern as the pixel core
- **Before D21**: each old member was marked `[Obsolete]` after its replacement shipped and removed in a later release that raised the plugin minimum version. Four process rules came with it: mark members and not whole interfaces, migrate host code before marking, report obsolete references at plugin load, offer conversion helpers for plugin user interfaces
- **Now**: the old members are removed on the version 4 line without that sequence
- **What remains of the process**: the conversion helpers in the WPF layer, and the member inventory, which becomes the removal list in [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md)

### D13: the deprecation window is one stable release

**Superseded by D21.** Members were to be obsolete for one full stable release and removed in the next. Version 4 has no deprecation window.

### D11: bitmaps on existing contracts become lazy during the transition

**Superseded by D21.** `IRenderedImage.Image` and `ImageSavedEventArgs.Image` were to keep their types and create the bitmap on first read. Version 4 removes both members, so no bitmap is created for a contract.

### D18: ImageSaved queues have a hard limit with a logged drop

Each `ImageSaved` subscriber has its own ordered queue. Past a set length, the oldest queued event for that subscriber is dropped, logged and shown as a notification.

- **Reason**: each queued event keeps a frame alive, and running out of memory during an unattended night is worse than a plugin missing a frame
- **Open**: the limit's value, set in M6 from measurements

### D19: ImageSaveMediatorX86 is removed at once

The x86 mediator existed for releases that shipped a 32-bit build. NINA builds for `win-x64` only, so the class is dead code. It is deleted in 3.x prework (roadmap entry P01 in [v3-prework](../../roadmap/v3-prework.md)) as dead-code cleanup, an exception to the version-4-only rule in D20 alongside the 3.x driver prework in HD16.

## Memory and display

### D12: the forced collection is removed

`GC.Collect()` at `NINA/ViewModel/ImageControlVM.cs:658` is removed in M3, gated on peak private bytes not rising.

- **Origin, stated by the owner**: the call was added because the garbage collector did not clean up fast enough after image memory was released. Without constant re-allocation it is no longer needed
- **Updated by D24**: the gate was to be measured with NINA v2 and with NINA v1, and the call could have stayed on the rendered-image path. Version 4 has one detector, so the gate has one configuration and the call has no place to stay

### D17: the panel shows a preview when the image fits and renders the visible region when zoomed in

**Changed by D21 in one point.** The image panel shows the preview proxy while the whole image fits. When the user zooms in, the panel renders only the visible region from the frame's samples, with a margin for panning. A zoomed-in view never shows downscaled pixels.

- **Rejected alternative**: swapping in a full-resolution bitmap on zoom, or always showing the full image
- **Consequence**: the image view becomes a viewport control, see [display-and-ui-thread](../04-target-design/display-and-ui-thread.md)
- **`IImageControlVM.Image`**: the owner had chosen to keep it at full resolution and mark it obsolete. Under D21 it is removed with the other bitmap members

## Recorded facts

Four statements from the owner or from analysis that the design relies on:

- **The 32-bit sample branch is an inactive experiment**: the `create32BitData` branch in `Flipped2DExposureData` exists for cameras that deliver more than 16 bits per pixel. It is not a defect, and the frame abstraction in D2 covers it
- **The `ImagePrepared` payload has no designed meaning**: the event is old, and passing the image from before stretch and detection is historical. The version 4 payload is designed without regard to it
- **Nothing reads panel state after prepare**: no code in the repository reads `ImageControl.Image` or `RenderedImage` after awaiting the prepare task; the only readers are XAML bindings. The prepare task can complete before the panel update
- **History list size is out of scope**: the unbounded history lists are tracked as a separate issue

One more statement belongs to the headless plan and is recorded here for reference: `Properties.Settings` is not concurrency safe, prevents concurrent plugin load and is replaced in version 4. No note in this vault designs that replacement.

## A mechanism kept for later: type forwarding

Type forwarding is not used for the pixel core (D9). It remains a tool for a split of `NINA.Core` or `NINA.Image` into Windows and neutral assemblies, where types keep their namespaces by design. Whether version 4 needs it at all is a question for [00-Headless-Index](../../headless-core/00-Headless-Index.md), because rebuilt plugins bind to wherever a type lives.

```csharp
// In the original assembly, after a type moved to another assembly
[assembly: TypeForwardedTo(typeof(NINA.Core.Enum.SensorType))]
```

Three facts from the analysis apply to any such use:

- **Whole types only**: a forwarder moves a whole type and keeps its namespace and name
- **Attributes can block a move**: `NoiseReductionEnum` has a `TypeConverter` attribute that references a `NINA.Core` class
- **Serialized type names**: sequence JSON stores assembly-qualified names (`NINA.Sequencer/Serialization/SequenceJsonConverter.cs:46`), so a moved sequence entity needs a round-trip test with old files

## How to change a decision

Edit this page first, then the notes that cite the decision. A decision is recorded here only when the project owner states it. A decision that changes an earlier one names it, and the earlier entry keeps its text with a note on what remains.
