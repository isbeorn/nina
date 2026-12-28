# NINA.Image Architecture

## Purpose

`NINA.Image` is the image-processing and file-format library. It turns exposures and files into N.I.N.A.'s internal image model, computes statistics and star analysis, and reads or writes supported image formats. It is the central place for image-file ingestion and persistence, so higher layers should not invent parallel FITS/XISF/TIFF/RAW loading or saving code.

Build shape from `NINA.Image.csproj`:

- Target framework: `net10.0-windows`
- Output type: `Library`
- WPF enabled
- Windows Forms enabled

## Top-Level Structure

- `ImageData/`
  Core image model and factories: `BaseImageData`, `ImageDataFactory`, `ExposureDataFactory`, `RenderedImage`, `ImageStatistics`, `ImageMetaData`, `StarDetectionAnalysis`
- `ImageAnalysis/`
  Processing and analysis algorithms: `StarDetection`, `StarAnnotator`, `BahtinovAnalysis`, `ContrastDetection`, histogram and image utility helpers
- `FileFormat/`
  File readers/writers for `FITS` and `XISF`, plus `FileSaveInfo`
- `RawConverter/`
  RAW conversion backend (`LibRawConverter`) and `RawConverterFactory`
- `Interfaces/`
  Image abstractions such as `IImageData`, `IRenderedImage`, `IExposureData`, `IRawConverter`

## Core Pipeline

The data flow is explicit in the code:

1. Exposure data is produced or loaded into an `IExposureData` implementation.
2. `ExposureDataFactory` and `ImageDataFactory` convert that data into `IImageData`.
3. `RenderedImage` turns `IImageData` into a `BitmapSource` and can re-render, stretch, debayer, annotate, and generate thumbnails.
4. `StarDetection` and related analysis classes update `StarDetectionAnalysis` and image statistics.
5. `BaseImageData.FromFile` and `SaveToDiskAsync` route supported on-disk formats through the shared image pipeline instead of having each feature parse files on its own.

## Key Types

- `ImageData/RenderedImage.cs`
  The main rendered-image wrapper used by higher layers. It bridges raw image data, WPF bitmap output, star detection, star annotation, stretching, and thumbnail generation.
- `ImageData/ExposureData.cs`
  Contains the `BaseExposureData` hierarchy and `ExposureDataFactory`.
  `RawBytesStream` marks the content of a RAW file that NINA read or downloaded itself, so the converter can keep the array as `RAWData`. Bytes from the public exposure data types are copied during the conversion, because a camera plugin may fill its buffer again. Do not wrap them in this type.
- `ImageData/BaseImageData.cs`
  Hosts the internal image representation and `ImageDataFactory`, and contains the central file load/save path for FITS, XISF, TIFF, RAW, and WIC-backed bitmap formats such as GIF/JPEG/PNG.
- `ImageAnalysis/StarDetection.cs`
  The built-in star detection implementation used throughout imaging, focusing, and sequence workflows.
- `FileFormat/FITS/FITS.cs`
  FITS loader built around the native CFITSIO wrapper, and the managed "legacy" writer, which is the default for saving.
- `FileFormat/FITS/CFitsioFITS.cs`
  FITS writer built around the native CFITSIO wrapper. Users opt in to it by turning off `FITSUseLegacyWriter`, and only this writer compresses.
- `FileFormat/XISF/XISF.cs`
  XISF loader/writer with checksum, compression, and attachment handling.
- `RawConverter/RawConverterFactory.cs`
  Creates the LibRaw converter. Legacy profile settings are retained only for migration compatibility.

## Pixel Ownership

- Statistics, preview, star detection and the save read the same `IImageArray` at the same time and without a copy. Nobody may write to the array after it was handed over.
- The stretch takes over the pixels of a `DebayeredImage`. Its `OriginalImage` is created on the first read and then debayers the frame again, so do not read it for every frame.
- `LRGBArrays` creates the channels of a debayered image when they are read for the first time. Code that neither changes the luminance nor hands it out uses `ReadOnlyLum`. `ReleaseLum` can then free it once the frame is processed. A luminance that was read through the public `Lum` stays with the frame, because the reader may have changed it.

## Bitmaps On Worker Threads

- Use `BitmapSource.Create`, `CopyPixels` and the WPF converters (`TransformedBitmap`, `CroppedBitmap`, `FormatConvertedBitmap`) on worker threads. `WriteableBitmap`, `RenderTargetBitmap` and visuals register a media context that keeps the dispatcher of the thread and its handles until the application exits. Code that needs them runs on its own thread and shuts down the dispatcher of that thread, like `AberrationInspectorVM` in `NINA`.
- `BitmapCopy.Create` detaches a scaled, cropped or converted bitmap from its source. `CachedBitmap` and `BitmapFrame` keep the full frame alive.
- `DisplayBitmap.Get` returns a copy in a format that WPF composes directly. Without it WPF converts the whole frame on the UI thread when it first draws it. The copy is shared by all users of a frame and lives as long as the frame. Only frozen images get one.
- `FrameReduction` creates thumbnails of 16 bit frames directly from their rows. Use it only when `DisplayBitmap.IsCopyExpected` is false, otherwise it is cheaper to share the display copy.
- `DisplayBitmap.WhenShown` completes when an `ImageView` has drawn the image and released the one before. It never completes without a panel, so image processing must not await it. `ReplacedFrameCollector` in `NINA` attaches a continuation instead.

## File Formats And Native Dependencies

The project is responsible for the code that understands supported image formats, but not for shipping every native dependency. The current code path in `BaseImageData` handles:

- FITS (`.fit`, `.fits`, `.fts`, `.fz`)
- XISF (`.xisf`)
- TIFF (`.tif`, `.tiff`)
- common WIC-backed bitmap formats such as GIF, JPEG, and PNG
- supported RAW DSLR formats through LibRaw (`.cr2`, `.cr3`, `.nef`, `.raf`, `.raw`, `.pef`, `.dng`, `.arw`, `.orf`, `.rw2`)

The executable project ships the runtime files such as:

- CFITSIO native DLLs used by FITS loading
- `libraw_0_22_1.dll`

The boundary is:

- parsing, conversion, and in-memory image handling live here
- runtime deployment of supporting binaries is handled by `NINA`
- callers should reuse this project's file-format support instead of inventing custom readers/writers elsewhere in the solution

## Saving Contracts

- Metadata never costs the pixels. Every writer skips generic headers without a keyword and logs an entry that it cannot store.
- Writers only create new files. This lets a failed attempt delete its partial file without touching an existing one, before the save queue tries again. `CFitsioFITS` files are not deleted.
- `CFitsioFITS` writes the header before the pixels, because CFITSIO otherwise moves the pixels when the header grows. Only a generic header that describes the pixel data, such as `BZERO`, makes it write the header last.
- Uncompressed XISF files are written straight from the pixel array of the image (`copyPixels: false`), so nobody may write to the array after it was handed over. The public `XISFData` constructors and `XISF.AddAttachedImage` copy, because their callers may change the array before they save.

## Dependency Position

Project references:

- `NINA.Core`
- `NINA.Astrometry`
- `NINA.Profile`
- `Accord.Imaging (NETStandard)`

`NINA.Image` is used by the equipment layer, plate solving, WPF/UI layers, the main app, and tests. That makes it a shared computational library rather than a feature module.

## Star Detection Contracts

- `StarDetection.GetResizeFactor` selects the size of the analyzed image. High sensitivity uses half the size up to 2.5 arcseconds per pixel or without a known scale and two thirds above, Highest always two thirds and Normal a width of 1552 pixels. No sensitivity goes below 1552 pixels. The scale includes the binning. A change shifts star count and HFR, which users compare with limits of their own, so it needs a release note.
- `CannyKernel`, `ResizeKernel`, `MedianKernel` and `StructureKernel` replace Accord filters inside the detection and return the same bytes. Plugins call the Accord filters directly, so their output is part of the contract as well. `StarDetectionKernelTest` and `AccordFilterEquivalenceTest` compare with reference implementations.
- `AggressiveOptimization` is for vector loops whose first frames were measured to be slow. Such methods have no precompiled code and are recompiled only after many calls. The attribute also turns off profile guided optimization and precompilation, so do not add it without a measurement.

## Contribution Notes

- Keep new image algorithms and format parsers here instead of duplicating them in equipment or UI code.
- If a feature needs to load or save FITS, XISF, TIFF, RAW, or other already-supported image files, route it through `NINA.Image` instead of inventing feature-local file parsing or persistence code.
- Prefer working against `IImageData`, `IExposureData`, and `IRenderedImage`; those are the stable seams the rest of the application already uses.
- If a change requires an extra native binary or helper executable, update the consuming runtime project as well; code changes here alone will not ship the dependency.
- Be careful with changes to image statistics or star detection, because those results are consumed in autofocus, plate solving, image history, and sequencing flows.
