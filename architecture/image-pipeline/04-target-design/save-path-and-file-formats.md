---
title: How frames are saved without waiting for the screen
tags:
  - target-design
  - save
  - file-formats
  - fits
area: target-design
status: active
contentType: Conceptual
---

# How frames are saved without waiting for the screen

The save worker keeps its queue, its events and its retry behavior. Two things change: it waits for analysis instead of for rendering and the panel, and the FITS writer converts samples in blocks instead of byte by byte. The contents of FITS and XISF files stay bit-identical. Moving the file formats into the pixel core is a later stage.

## What the save worker needs from a frame

Writing a file needs 4 inputs, and only one of them depends on analysis:

| Input | Source | Depends on |
| --- | --- | --- |
| Samples | `IImageData.Data` | Capture |
| Metadata and headers | `IImageData.MetaData`, mutable by `BeforeImageSaved` handlers | Capture and plugins |
| File name | Pattern template plus `GetImagePatterns()` | Analysis, for the HFR and star count patterns |
| Custom patterns | `BeforeFinalizeImageSaved` handlers | Plugins, which receive the frame and its analysis |

In 3.x, FITS and XISF save directly from sample arrays, whereas `BaseImageData.SaveTiff` (`NINA.Image/ImageData/BaseImageData.cs:427-468`) calls `RenderBitmapSource()` at line 465 and writes through WPF `TiffBitmapEncoder`. In version 4, headless TIFF writing (16-bit Uncompressed, LZW and ZIP with stringified FITS header cards in `ImageDescription` or `Title`) uses `Magick.NET-Q16` per revised decision HD31 (2026-12-21) in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md), so no save format depends on a WPF bitmap or on a rendered image.

## The wait rule for the save worker

The worker always waits for analysis and never for presentation. In 3.x it awaits a prepare task that the caller passes in (`NINA/ViewModel/ImageSaveController.cs:91`), and that task includes rendering, the panel update and the forced collection. In version 4 the pipeline service tells the worker when a frame's analysis is complete, see [frame-pipeline-orchestration](frame-pipeline-orchestration.md).

A stricter optimization exists and is not part of this design: skip the wait when the file pattern contains no analysis value and no `BeforeFinalizeImageSaved` handler is attached. It is excluded because `ImageSaved` subscribers read the analysis from the event arguments, and the worker cannot know which of them need it complete.

The save cycle loses rendering, stretching, the panel update and the forced collection from its wait. The remaining wait is detection and statistics on the frame. It is measured in M4, not predicted here.

## What stays unchanged in the save controller

The controller's observable behavior is part of the version 4 contract as it is in 3.x. These parts stay:

- **Queue**: bounded by `SaveQueueSize`, 2 by default, with one worker
- **Event order**: `BeforeImageSaved`, wait for analysis, `BeforeFinalizeImageSaved`, write, `ImageSaved`
- **Retry**: 3 attempts, 1s apart (`ImageSaveController.cs:103`)
- **Timeout**: 5 minutes per file (`ImageSaveController.cs:79`)
- **Failure reporting**: `ImageSaveFailed` with the failure stage

## How the FITS writer changes

The uncompressed FITS (Flexible Image Transport System) writer calls `Stream.WriteByte` twice per pixel (`NINA.Image/FileFormat/FITS/FITSData.cs:27-31`). For each sample it subtracts 32,768 and writes the result in big-endian order.

The replacement processes a block of samples at a time:

1. Rent a buffer of a fixed size from the array pool
2. Copy a block of samples into it and flip the top bit of each, which equals subtracting 32,768 in 16-bit arithmetic
3. Reverse the byte order of the block with `BinaryPrimitives.ReverseEndianness`
4. Write the block with one `Stream.Write` call
5. Repeat until the frame is written, then write the padding in one call

The padding loop at `FITS.cs:208` and the XISF (Extensible Image Serialization Format) padding loop in `XISF.cs:566` get the same single-call treatment.

## How the writer change is proven safe

The gate is byte equality of files. A test writes the reference frames with the old and the new writer and compares SHA-256 hashes. The reference set includes an odd pixel count, a frame smaller than one block and a frame of exactly one block.

The compressed FITS path through CFITSIO is untouched. TIFF and XISF writing were not measured; M0 adds them to the baseline before anything changes there.

## File formats and the pixel core

File formats stay in `NINA.Image` in this redesign. The writers read `ImageMetaData`, which references `NINA.Astrometry` and `NINA.Profile` types, see [wpf-and-gdi-reach](../02-current-state/wpf-and-gdi-reach.md).

A later stage can move the sample encoding into the pixel core behind a neutral header model. That stage is listed in [roadmap](../05-milestones/roadmap.md) under later work and has no milestone yet.

## Loading files

File loading is outside the measured path, and version 4 makes 2 changes there. Today `BaseImageData.FromFile` decodes GIF, TIFF, JPEG and PNG through WPF bitmap decoders (`NINA.Image/ImageData/BaseImageData.cs:573-589`) and FITS through CFITSIO with 2 file-sized copies (`NINA.Image/FileFormat/FITS/FITS.cs:42-109`). Under revised decision HD31 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md), headless TIFF, PNG, JPEG and GIF decoding moves to `Magick.NET-Q16` so `NINA.Image` drops its WPF decoder dependency; FITS loading stays unchanged, and its cost is not measured.

The second change: a loaded frame enters the same frame pipeline as a captured one, so reopening a thumbnail no longer competes with a sequence frame for a shared lock.
