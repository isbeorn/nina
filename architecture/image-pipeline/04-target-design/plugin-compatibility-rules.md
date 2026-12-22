---
title: What changes for plugins in version 4 and the rules that apply from then on
tags:
  - target-design
  - plugins
  - compatibility
  - api
  - version-4
area: target-design
status: active
contentType: Reference
---

# What changes for plugins in version 4 and the rules that apply from then on

Version 4 does not keep the image pipeline's plugin contracts compatible with 3.x. Every plugin is rebuilt, and a plugin that touches images changes the code that does. This page lists the members that version 4 removes with their replacements, the behavior that changes, the 6 rules that version 4 pipeline contracts follow, 2 rules for plugin code and the stability rule that holds from version 4.0 on. Decisions D7, D20 to D22 and D25 to D29 in [decision-log](../03-decisions/decision-log.md) set this; the 3.x inventory behind this page is in [plugin-facing-contracts](../02-current-state/plugin-facing-contracts.md).

## What version 4 means for a plugin

Four facts apply to every plugin, whether it uses the image pipeline or not. [version-4-strategy](../../version-4-strategy.md) names the decision behind each:

- **A new folder**: version 4 reads plugins from `%LOCALAPPDATA%\NINA\v4\Plugins\4.0.0` and starts with none installed (decisions D22 and D29)
- **A rebuild**: a plugin runs on version 4 only after its author builds it against the version 4 packages
- **3.x stays as it is**: the 3.x plugin folder and the 3.x contracts do not change; version 4 replaces the 3.x application and leaves this folder in place for a return
- **Direct removal**: a removed member is gone in version 4, and no earlier release announces it in the compiler or at plugin load (decision D21)

## The six rules for version 4 pipeline contracts

Each rule applies to the pipeline's contracts in `NINA.Image`, `NINA.Equipment`, `NINA.WPF.Base` and the event argument types:

1. **Neutral signatures**: a contract member uses pixel core and base class library types only; no `BitmapSource`, no `System.Drawing` type, no Accord type
2. **Rendering is an operation**: no contract stores or hands out a full-resolution rendered image; a consumer calls the render operation and owns the buffer it gets
3. **Stated ownership**: every member that hands out pixel memory documents who owns it and for how long it may be read, see [memory-and-buffer-ownership](memory-and-buffer-ownership.md)
4. **Stated delivery**: every event documents its thread kind, its order and what happens when a handler is slow, see [events-and-plugin-fan-out](events-and-plugin-fan-out.md)
5. **Provenance on results**: every analysis result names the detector and the measurement version that produced it
6. **Conversion at the edge**: `BitmapSource` appears only in WPF views and in the conversion helpers of the WPF layer

View models and controls that exist to drive WPF views are outside rule 1, because they hold WPF types by nature.

## Two rules for plugin code

Two rules bind the plugin itself, not a contract signature:

- **Frame lifetime**: a plugin reads a frame's samples inside its handler. To keep them it takes a lease and releases it, or it copies. A read after the handler ended without a lease fails with an exception (decision D25, see [memory-and-buffer-ownership](memory-and-buffer-ownership.md))
- **Own dependencies**: a plugin ships every third-party assembly it uses beyond the NINA packages and their publicly declared dependencies, and does not bind to copies that the host happens to ship (decision D29)

The second rule matters here because 15 published plugins reference Accord types and bind to the host's copies today ([published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md)), see [accord-removal-stages](accord-removal-stages.md).

## Which members version 4 removes

A member is removed when its signature needs a type from WPF, `System.Drawing` or Accord, or when it exists only for such a member. One row has a different reason: the frame array leaves because pooled buffers need a stated lifetime (decision D25). The first list, from code reading:

| Member | Type that causes it | Replacement | Removed in |
| --- | --- | --- | --- |
| `IStarDetection` with `Detect(IRenderedImage, PixelFormat, ...)` | `IRenderedImage`, `PixelFormat` | The frame-based detector contract under a new name, proposed as `IFrameStarDetector` (decision D27) | `M2` |
| `StarDetectionParams.MatchStarPositions`, `DetectedStar.Position`, `StarDetectionResult.BrightestStarPositions` | `Accord.Point` | Members with a core point type | `M2` |
| `DetectedStar.BoundingBox` (6 published plugins) | `System.Drawing.Rectangle` | Core rectangle type | `M2` |
| `StarDetection` (NINA v1), `NoBlurCannyEdgeDetector` | Accord, GDI+ | NINA v2 | `M2` |
| `ColorRemappingGeneral`, `BayerFilter16bpp` | Accord base classes | Pixel core stretch and debayer | `M3` |
| `ImageUtility` methods that take or return `Bitmap` or `BitmapSource`, `FastGaussianBlur(Bitmap)` | GDI+, WPF | Pixel core operations plus the conversion helpers below | `M3`, `M6`, `M7` |
| `IImagingMediator.PrepareImage` and `IImagingMediator.CaptureAndPrepareImage` returning `Task<IRenderedImage>`, `IImageControlVM.PrepareImage`, `IImagingVM.PrepareImage`, `IImagingVM.CaptureAndPrepareImage`, the prepare-task parameter of `IImageSaveMediator.Enqueue` | `IRenderedImage` | The pipeline entry points in [frame-pipeline-orchestration](frame-pipeline-orchestration.md) | `M4` |
| `IImageArray.FlatArray`, `IImageArray.FlatArrayInt` (`NINA.Image/Interfaces/IImageArray.cs:19`) | No lifetime rule | Read-only samples with the frame lifetime rule and a lease | `M4` |
| `IImageControlVM.Image`, `IImageControlVM.RenderedImage`, `IImagingMediator.SetImage(BitmapSource)`, `IImagingVM.SetImage(BitmapSource)`, `Thumbnail.ThumbnailImage` | `BitmapSource`, `IRenderedImage` | No full-resolution member; `SetImage` with a core buffer; preview buffer on thumbnails | `M5` |
| `ImageSavedEventArgs.Image` | `BitmapSource` | The preview buffer and the render operation | `M6` |
| `ImagePreparedEventArgs.RenderedImage`, `BeforeFinalizeImageSavedEventArgs.Image`, `BeforeImageSavedEventArgs.ImagePrepareTask` (`Task<IRenderedImage>`) | `IRenderedImage` | Frame, analysis and preview on the event arguments | `M6` |
| `IRenderedImage` with `Image`, `OriginalImage`, `GetThumbnail`; `RenderedImage` | `BitmapSource` | The render operation and the preview downscale | `M6` |
| `IDebayeredImage` (12 published plugins), `DebayeredImage`, `DebayeredImageData.ImageSource` | `BitmapSource`, `IRenderedImage` | Core debayered buffer and planes | `M6` |
| `IImageData.RenderBitmapSource`, `RenderImage`, `IExposureDataFactory.CreateImageArrayExposureDataFromBitmapSource`, `CreateRenderedImageFromBitmapSource` | `BitmapSource`, `IRenderedImage` | The render operation and array-based factory methods | `M6` |
| `IStarAnnotator.GetAnnotatedImage` | `BitmapSource` | UI viewport overlays (`M5`) plus optional `Magick.NET-Q16` pixel rasterization (HD31) | `M5`, `M6` |
| `IContrastDetection.Measure`, `BahtinovImage.Image` | `IRenderedImage`, `BitmapSource` | Frame-based contrast measure and core Bahtinov geometry result | `M7` |
| The `Accord.Imaging` fork and the package `NINA.Accord.Imaging` | Accord | Pixel core modules; a plugin's own copy of the fork | `M7` |

Decisions D26 and D27 fix 4 of these replacements: no successor for `IRenderedImage`, prepare and save without a prepare task, `SetImage` with a core buffer and a new name for the detector contract. Member names and the other replacement shapes are proposed until the milestone named settles them.

## How the complete list is produced and kept

Two artifacts from [m0-safety-net-and-baselines](../05-milestones/m0-safety-net-and-baselines.md) make the list complete and keep it current:

- **The removal list**: a checked-in file with one row per member, produced by a metadata scan for signatures that reference one of the 3 type families, with replacement, milestone and the installed plugins that reference the member
- **The public API difference**: generated from the last 3.x packages and the current version 4 build; it shows every removed, changed and added public member, including those outside this vault's scope

Neither is a compatibility gate. They are the source of the plugin author guide in [m8-version-4-release-gates](../05-milestones/m8-version-4-release-gates.md), and a milestone that removes a member updates the list in the same change.

## Bitmaps for plugin user interfaces

Plugins are WPF code, and a plugin that shows an image still needs a `BitmapSource`. The contracts hand out core buffers; the WPF layer offers explicit conversion:

```csharp
// Extension methods in the WPF layer; names are placeholders
BitmapSource small = preview.ToBitmapSource();
BitmapSource full = renderedBuffer.ToBitmapSource();
CoreImageBuffer buffer = existingBitmap.ToCoreImageBuffer();
```

Both directions are provided: `CoreImageBuffer` to frozen `BitmapSource` for display, and `BitmapSource` to `CoreImageBuffer` for plugins that hand a finished image to `IImagingMediator.SetImage` (matching [m5-display-proxy-and-ui-thread](../05-milestones/m5-display-proxy-and-ui-thread.md)). The helpers are safe to call on a pool thread. They are WPF utilities and not pipeline contracts. The assembly that holds them follows the layering in [target-package-layout](../../headless-core/03-target-design/target-package-layout.md); in today's structure that is `NINA.WPF.Base`.

## Behavior that changes

Five observable behaviors differ from 3.x. Each is listed so that an author can check a port against it:

| Change | Who observes it | Where it is defined |
| --- | --- | --- |
| `ImageSaved` arrives in frame order, one frame at a time per subscriber, from a queue with a hard limit | A plugin whose handler is slower than the frame period: it falls behind and, past the limit, misses the oldest queued frame | [events-and-plugin-fan-out](events-and-plugin-fan-out.md) |
| Preparing a frame completes before the image panel shows it | A plugin that awaits prepare and then reads the panel | [frame-pipeline-orchestration](frame-pipeline-orchestration.md) |
| No full-resolution bitmap exists unless a consumer renders one | A plugin that took the bitmap from an event or from the panel | This page |
| A frame's samples are readable during the handler; a later read without a lease fails | A plugin that stores the frame or its array and works on it later | [memory-and-buffer-ownership](memory-and-buffer-ownership.md) |
| HFR values and star counts come from NINA v2 | A plugin that stores or compares these values across versions | [star-detection-in-the-pixel-core](star-detection-in-the-pixel-core.md) |

## Values that stay equal

Version 4 changes contracts, not results that users rely on outside the detector. Each of these has a stored reference and a test:

| Value | Reference | Test |
| --- | --- | --- |
| Image statistics | Values from `ImageStatistics.Create` on the reference frames | Integer values and histogram equal; floating-point values within a stated tolerance |
| Mono stretch | Stretch tables and stretched-sample hashes from 3.x | Equal; it is integer table lookup on the same mono inputs |
| Color stretch after new debayer | Reference color frames from 3.x | Documented pixel and statistical tolerances rather than bit-for-bit hash equality against `BayerFilter16bpp` |
| FITS and XISF files | Files from the 3.x writers | SHA-256 equality |
| Contrast measures | Values from 3.x on the reference frames | Within a stated tolerance; same best-focus position on recorded runs |

NINA v2 results are a new measurement and have no equality contract with v1.

## Checks against real plugins

A version 4 nightly has no installed plugins at first, so the per-milestone plugin run of the earlier plan has nothing to run. Decision D29 sets no plugin gate and no port gate. Two things take the place of that run:

- **Plugin fixtures in the test project**: one fixture per contract, written like a plugin: a detector, an annotator and an event consumer that reads frame, analysis and preview and keeps one frame through a lease
- **Preview packages**: the version 4 nightly publishes packages as soon as a contract exists, so an author can build against it and report a gap before version 4.0; no port is required, and no milestone waits for one

Four installed plugins use the pipeline most, from the baseline trace and the metadata scan of the development PC. They show which uses the fixtures have to cover:

- **Advanced API**: subscribes to `ImageSaved` and `ImagePrepared` and encodes the full bitmap, measured in the baseline
- **Hocus Focus**: replaces the detector and the annotator; references Accord imaging, math and statistics types
- **Livestack**: references `Accord.Point` and the base class of `ColorRemappingGeneral`
- **Three Point Polar Alignment**: references `Accord.Point` and Accord geometry types

[published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md) has the count per removed member for all 127 published plugins that target 3.x. It adds 2 detector plugins to the list above, ExoPlanets and SpeckleInterferometry, which also reference Accord imaging types, and RGB HFR Analyzer as a fourth detector.

## The rules after version 4.0

The freedom to redesign ends with the version 4.0 stable release, but the contracts are not frozen. Decision D29 records the rule that the headless plan numbers HD18:

- **Planned stability**: contracts are designed to stay as they are after version 4.0
- **Additions are allowed**: a new member or a new type can ship in any 4.x release
- **A small break is possible**: when a gap is found, a minor version may change a member; the release notes name the change a plugin has to make
- **Visible in review**: a public API baseline shows every removed or changed member; the API difference tool from `M0` is the candidate

The pixel core follows the same rule. It has NINA's version (decision D28), its API is stable from version 4.0 in the sense above (decision D10) and it has its own API baseline from `M1`.
One consequence shapes the milestones: a contract gap that an author finds after version 4.0 costs every affected plugin a new build if it needs a break. The preview packages are the time to find it.

## User data

Contracts break in version 4; user data does not (decision D23). Two pipeline items are stored in user data:

- **Detector selection in profiles**: stored by identity under the detector contract's type name (`NINA/Utility/PluggableBehaviorSelector.cs:43`); the contract gets a new name (decision D27), so the migration rewrites the key, maps the built-in NINA v1 to NINA v2 and keeps a plugin detector's selection, see [m8-version-4-release-gates](../05-milestones/m8-version-4-release-gates.md)
- **Sequences, templates and targets**: they stay in their folders and keep one format that 3.x and version 4 both read (decision D29); no sequence item changes its properties through this redesign, so the pipeline adds nothing that would break that

The profile migration works on a copy. A 3.x profile is never modified.
