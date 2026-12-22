---
title: How each camera family delivers its frame buffer
tags:
  - current-state
  - cameras
  - memory
area: current-state
status: active
contentType: Reference
---

# How each camera family delivers its frame buffer

Native camera drivers allocate one `ushort[]` per exposure and fill it without a further copy. ASCOM cameras add one conversion pass and one unused allocation. Digital single-lens reflex (DSLR) cameras add raw-file copies. No family pools or reuses buffers. This page records the path per family from code reading; the baseline capture did not exercise any of it.

## The shared tail after the driver

Every non-raw driver hands its array to `ImageArrayExposureData`, and nothing copies it afterwards:

- **Wrap**: the constructor stores the array in `new ImageArray(input)` (`NINA.Image/ImageData/ImageArrayExposureData.cs:41`)
- **Convert**: `ToImageData` returns a `BaseImageData` around the same array (`ImageArrayExposureData.cs:61-70`)
- **Defer**: `BaseImageData` computes nothing eagerly; statistics are an `AsyncLazy` (`NINA.Image/ImageData/BaseImageData.cs:58-67`)
- **Metadata**: `CameraVM.Download` sets metadata and does no pixel work (`NINA.WPF.Base/ViewModel/Equipment/Camera/CameraVM.cs:895-915`)

Because the next exposure downloads before the previous frame finishes processing, two full frames coexist in memory during a sequence (`NINA/ViewModel/ImagingVM.cs:246-250`).

## Allocations and copies per family

The table counts full-frame buffers allocated on the NINA side and full-frame copy or conversion passes per exposure:

| Family | Buffers | Passes | Notes |
| --- | ---: | ---: | --- |
| ZWO ASI | 1 | 0 | SDK fills a pinned `ushort[]` (`ASICamera.cs:395-440`) |
| QHY, 16-bit | 1 | 0 | `GetSingleFrame` into `ushort[]` (`QHYCamera.cs:1120-1180`) |
| QHY, 8-bit | 2 | 1 | Extra `byte[]` and a widening loop |
| ToupTek family | 1 | 0 or 1 | Optional in-place shift when bit scaling is on (`ToupTekAlikeCamera.cs:868-950`) |
| Atik | 1 | 1 | Managed copy from the SDK's native buffer (`AtikCamera.cs:742-785`) |
| FLI | 1 | 0 | Uninitialized array, row-by-row read (`FLICamera.cs:787`) |
| SBIG | 1 | 0 | Line readout into a pinned array (`SbigSdk.cs:728-815`) |
| Moravian | 1 | 0 or 1 | Optional in-place shift (`MoravianCamera.cs:484-560`) |
| PlayerOne, SVBony native | 1 | 0 or 1 | Through `GenericCamera` (`GenericCamera.cs:244-271`) |
| ASCOM and Alpaca | 2 plus the driver's array | 1 | See the next section |
| Canon | 1 `byte[]` of file size | 1 | `Marshal.Copy` from the SDK stream (`EDCamera.cs:507-575`) |
| Nikon | 1 `byte[]` of file size | 1 | `MemoryStream.ToArray()` (`NikonCamera.cs:696-714`) |

All camera paths are under `NINA.Equipment/Equipment/MyCamera` or `NINA.Equipment/SDK`.

## The ASCOM conversion path

ASCOM drivers return a two-dimensional array in column order, and NINA transposes and narrows it into a row-order `ushort[]`. The work runs in the `Flipped2DExposureData` constructor (`NINA.Image/ImageData/ExposureData.cs:66-85`).

Two properties of the conversion cost time and memory:

- **Unused allocation**: `FlipAndConvert2d` allocates a full-frame `ushort[]` that no code path uses, then each `ProcessAs` helper allocates its own (`ExposureData.cs:215`, `ExposureData.cs:152`)
- **Strided writes**: the loop writes to `(i % height) * width + row`, so consecutive writes are `width` elements apart (`ExposureData.cs:157-165`)

A driver that returns `int[,]` holds 104 MB for a 26 MP frame before NINA's conversion. The size of the driver-side array was not measured.

## The path for more than 16 bits per pixel

The constructor contains a branch that keeps `int` samples when `create32BitData` is set (`ExposureData.cs:78-82`). This branch is an inactive experiment for cameras that deliver more than 16 bits. The constructor tests the property on line 78 and assigns it on line 84, so the profile setting has no effect yet.

`ImageArrayInt` is the matching container. Its `FlatArray` property allocates a clamped `ushort[]` on first access and keeps both arrays alive (`NINA.Image/ImageData/ImageArray.cs:62-81`).

## The raw-file path for DSLR cameras

DSLR frames arrive as a raw file and decode through LibRaw. `RAWExposureData.ToImageData` produces 4 buffers per frame:

1. The camera's `byte[]`, still referenced by the exposure object
2. A copy from `MemoryStream.ToArray()` inside the converter (`NINA.Image/RawConverter/LibRawConverter.cs:61-65`)
3. LibRaw's native unpack buffer, size not measured
4. The managed `ushort[]`, copied row by row (`LibRawConverter.cs:269-305`)

## The simulator and why it hides this path

The simulator's image mode loads its file once and returns the same `IImageData` instance for every exposure (`NINA.WPF.Base/Model/Equipment/MyCamera/Simulator/SimulatorCamera.cs:415`). The baseline capture therefore contains no per-frame buffer allocation, no conversion and no statistics pass.

Two other simulator modes exercise the path: random mode allocates and fills a new array per frame, and directory mode loads the next file per exposure. [m0-safety-net-and-baselines](../05-milestones/m0-safety-net-and-baselines.md) uses them for the follow-up capture.
