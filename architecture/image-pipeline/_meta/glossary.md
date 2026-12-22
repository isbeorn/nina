---
title: Terms used in the image pipeline vault
tags:
  - meta
  - glossary
area: meta
status: active
contentType: Reference
---

# Terms used in the image pipeline vault

This page defines each term the vault uses in a specific sense. Other notes link here instead of repeating a definition.

## Image and measurement terms

These terms describe pixel data and the values NINA derives from it:

- **Frame**: one exposure as delivered by the camera: samples in row order, 16-bit unsigned or 32-bit, plus the layout and the metadata
- **Linear data**: pixel values as the sensor reported them, before any stretch
- **Stretch**: the midtone transfer function NINA applies for display, built from the image median and median absolute deviation in `ImageUtility.GetStretchMap`
- **CFA (color filter array)**: the mosaic of red, green and blue filters on a one-shot-color sensor; a CFA frame holds one color sample per pixel
- **Debayer**: interpolating a CFA frame into full red, green, blue and luminance planes
- **HFR (half flux radius)**: the radius around a star centroid that encloses half of its background-subtracted flux
- **FWHM (full width at half maximum)**: the width of a star profile at half its peak value
- **Star detection analysis**: the per-frame result object `IStarDetectionAnalysis` with HFR, star count and the star list

## Pipeline terms

These terms name stages and components of the current and the target pipeline:

- **Prepare**: in 3.x, the combined stage in `ImageControlVM.PrepareImage` that renders, debayers, stretches, detects stars and updates the image panel; in version 4, analysis plus the `ImagePrepared` notification
- **Pixel core**: the public, platform-neutral library that holds the pixel-level algorithms, described in [pixel-core](../04-target-design/pixel-core.md)
- **Frame pipeline**: the proposed service that orders analysis, persistence, presentation and notification for each frame, described in [frame-pipeline-orchestration](../04-target-design/frame-pipeline-orchestration.md)
- **Preview proxy**: a downscaled, stretched 8-bit image sized for the screen, described in [display-and-ui-thread](../04-target-design/display-and-ui-thread.md)
- **Render operation**: a pixel core call that turns a frame or a region of it into a stretched image buffer for the consumer that asked
- **Core image buffer**: the pixel core's type for rendered output and previews; version 4 contracts use it where 3.x used `BitmapSource`
- **Fan-out**: delivery of one frame event to every subscriber, built-in or plugin
- **Frame pool**: the host-owned pool that frame buffers are rented from and returned to, described in [memory-and-buffer-ownership](../04-target-design/memory-and-buffer-ownership.md)
- **Lease**: one holder's counted hold on a frame; the buffer returns to the pool when the last lease is released
- **Scoped view**: the memory a consumer reads a frame through; it fails on a read after the handler ended or the lease was released
- **Scratch pool**: the pixel core's pool for working buffers that live for one call

## Detector terms

Two built-in star detectors exist, one in 3.x and one on a branch:

- **NINA v1**: the detector `NINA.Image.ImageAnalysis.StarDetection` that 3.x ships, which finds candidates on the stretched 8-bit image with Accord filters; version 4 does not contain it
- **NINA v2**: the linear-data detector, implemented as `RawStarDetection` on `experiments/star-detection-v2` and built in the pixel core for version 4, described in [prior-star-detection-work](../01-evidence/prior-star-detection-work.md)
- **Fingerprint**: a stored v1 result for one image and one setting; 84 exist on the v2 branch and serve as comparison data when v2 is validated against v1
- **Frame-based detector contract**: the one detector contract of version 4, which takes frame data and returns results with pixel core types; it replaces `IStarDetection` under a new name, proposed as `IFrameStarDetector`
- **Provenance**: the detector identity and measurement version that every analysis result reports

## Version 4 terms

These terms describe how the redesign reaches users:

- **Version 4 line**: the long-running major line on `develop` after 3.x moves to a release branch; all redesign work from this vault happens there, and prework such as `P01` runs on 3.x
- **Direct replacement**: a contract is removed in the change that introduces its successor, without a release that marks it obsolete first
- **Removal list**: the checked-in list of pipeline contract members that version 4 removes, with replacement and milestone, produced in M0
- **Public API difference**: the generated comparison of the public API of the last 3.x packages with a version 4 build
- **Plugin author guide**: the document that tells an author how to port each use of a removed member, built from the removal list
- **Copy and migrate**: version 4 copies 3.x profiles, settings and the database on first start and migrates the copy; 3.x files are never modified. Sequences, templates and targets are not copied; they stay in place in a format both versions read
- **Version 4 data folder**: `%LOCALAPPDATA%\NINA\v4`, which holds the migrated data and the plugin folder `Plugins\4.0.0`
- **Planned stability**: the rule that plugin-facing contracts are designed to stay after version 4.0, while a minor version may contain a small, deliberate break where a gap is found
- **Preview packages**: the packages that the version 4 nightly channel publishes before version 4.0, against which an author can build a plugin

## Runtime and platform terms

These terms come from .NET and Windows Presentation Foundation (WPF):

- **GC (garbage collector)**: the .NET memory manager; an induced GC is one that code requests with `GC.Collect()`
- **LOH (large object heap)**: the heap region for objects of 85,000 bytes or more, collected only with generation 2
- **Native copy**: pixel memory that WPF or GDI+ owns outside the managed heap, invisible to GC accounting
- **UI thread**: the WPF dispatcher thread that renders the window and handles input
- **DUCE**: the WPF composition layer; `BitmapSource.get_DUCECompatiblePtr` converts a bitmap into a format that layer can draw
- **MEF (Managed Extensibility Framework)**: the composition system NINA uses to load plugins and inject host services
- **Accord**: the archived Accord.NET framework; NINA builds `Accord.Imaging` from an in-repo source fork, see [accord-usage-inventory](../02-current-state/accord-usage-inventory.md)
