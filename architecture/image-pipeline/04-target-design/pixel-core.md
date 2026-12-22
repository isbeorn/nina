---
title: What the pixel core contains and which rules it follows
tags:
  - target-design
  - pixel-core
  - cross-platform
area: target-design
status: active
contentType: Reference
---

# What the pixel core contains and which rules it follows

The pixel core is a public library that holds every algorithm that reads or writes pixel samples. It targets plain `net10.0`, takes spans and plain parameter values and writes into caller-provided or pooled buffers. It is designed for speed and low allocation, not for reproducing Accord's output. Its name is `NINA.PixelCore`. Decisions D4, D5 and D8 to D10 in [decision-log](../03-decisions/decision-log.md) define it; D6 removes the need for any Accord-compatible code inside it. Version 4 contracts use its types directly in their signatures (decision D21). The frame pool and the lease types live in it (D25), and it has the same version as NINA (D28).

## Quality goals

The owner set 4 goals in D5. Each has a check that runs in the test or benchmark suite:

| Goal | Meaning | Check |
| --- | --- | --- |
| Structure | A library with a deliberate module layout, usable without NINA | API design review before the first release; an API baseline afterwards |
| No Windows dependency | Runs wherever .NET runs | A test fails on any assembly reference outside the base class library |
| Minimal allocation | No heap allocation for frame-sized data on the steady-state path | Per-operation allocation assertions in tests and benchmark memory columns |
| Speed | Current best-practice algorithms, vectorized kernels | BenchmarkDotNet workloads at 6.5 MP, 26 MP and 61 MP with recorded baselines |

## Rules the compiler and the reviewers enforce

Seven rules define the boundary:

- **Target framework**: `net10.0`, without `-windows`, `UseWPF` or `UseWindowsForms`
- **References**: the base class library only; no `NINA.Core`, no Accord, no `System.Drawing`, no WPF
- **Inputs**: `ReadOnlySpan<T>` or `ReadOnlyMemory<T>` over the caller's array, plus plain parameter records
- **Outputs**: frame-sized results go into a destination the caller passes or into a pooled buffer with an explicit owner
- **No ambient state**: no profile access, no static logger, no dispatcher, no mutable static fields
- **Diagnostics by return value**: stage timings and scratch volumes return in a result value instead of log calls
- **Stated numerical behavior**: each operation documents its border handling, rounding and tolerance; a scalar fallback exists for every vectorized kernel and both pass the same tests

`NINA.Image` maps profile settings, `ApplicationStatus` progress and logging onto these plain inputs and outputs.

## The frame abstraction and sample depth

A frame in the core is a layout description plus a block of samples. The sketch shows the shape, not a final API:

```csharp
public enum SampleFormat { UInt16, Int32 }

public readonly record struct FrameLayout(
    int Width,
    int Height,
    int BitDepth,
    SampleFormat Format,
    CfaLayout Cfa);

public readonly struct Frame<T> where T : unmanaged {
    public FrameLayout Layout { get; }
    public ReadOnlyMemory<T> Samples { get; }
}
```

`Frame<T>` wraps memory it does not own, so creating one copies nothing. `CfaLayout` names the color filter array (CFA) layouts that `SensorType` defines today, plus monochrome. The core owns these types (D9); `NINA.Image` maps `SensorType` in image metadata to `CfaLayout` and hands the image data object's samples to the core as a `Frame<T>`.

`SampleFormat.Int32` is the place for cameras that deliver more than 16 bits per pixel. `NINA.Image` builds a `Frame<int>` when the inactive experiment in `Flipped2DExposureData` becomes active. Which modules need an `int` path first is listed in [open-questions](../06-open-items/open-questions.md).

## The frame pool and leases

Decision D25 makes frame buffers pooled and leased from version 4.0. The core provides the types, and the host owns the pool:

- **Frame pool**: hands out a buffer for a layout and takes it back when its last lease is released
- **Lease**: one holder's counted hold on a frame; released with `Dispose`
- **Scoped view**: the memory a consumer reads through; a read after the handler ended or after the lease was released fails instead of returning another frame's samples
- **Host-owned instance**: the core defines the pool type, the host registers one shared instance through dependency injection, and no core algorithm keeps a frame

[memory-and-buffer-ownership](memory-and-buffer-ownership.md) holds the rule, a sketch of the types and the outcome of each mistake. Names and members are part of the API review.

## Modules and what each one serves

The core contains what the redesigned pipeline needs, not a copy of the Accord filter catalog. Each module has a consumer and a verification method:

| Module | Serves | Verified against |
| --- | --- | --- |
| Statistics and histogram | `IImageStatistics`, stretch parameters | Current `ImageStatistics.Create` values: integer values and histogram equal, floating-point values within tolerance |
| Stretch table and application | Display, preview, the render operation | Current stretch tables and stretched samples, exactly; it is integer table lookup |
| Debayer | Color display, color analysis | Synthetic mosaics with known color planes; current output as a regression reference |
| Region render and preview downscale | Image panel viewport, thumbnails, event payload | Synthetic frames; a region equals the same region of a full render |
| Background and noise estimation | NINA v2 detection | The v2 test suite |
| Scale-space filtering | NINA v2 detection | The v2 test suite |
| Source extraction and measurement | NINA v2 detection | The v2 test suite; synthetic stars with known HFR and position |
| Edge and line detection | Bahtinov analysis | Synthetic line images with known angles; recorded mask frames |
| Contrast measures | Contrast-based autofocus | Current values within tolerance; same best-focus position on recorded focus runs |
| Depth and layout conversion | Camera adapters, file load | Round-trip and boundary tests |

The 3 rows for NINA v2 detection already exist as code on the v2 branch, see [prior-star-detection-work](../01-evidence/prior-star-detection-work.md).

## What the core does not contain

Three things stay out on purpose:

- **NINA v1 detection**: it is not ported; version 4 deletes it, and it stays available in 3.x (D6, D24)
- **Accord-compatible kernels**: no module reproduces an Accord filter bit for bit
- **File formats and metadata**: they depend on `ImageMetaData` and stay in `NINA.Image`, see [save-path-and-file-formats](save-path-and-file-formats.md)

## Resource policy for every module

The core adopts the policy that NINA v2 already implements (`experiments/star-detection-v2:NINA.Image/RAW_STAR_DETECTION_DESIGN.md`, section "Resource and cancellation policy"):

- **Bounded parallelism**: 1 worker per megapixel, at most 8 and at most the processor count; the caller can lower the bound
- **Scratch ownership per call**: each call rents its buffers and returns them in a `finally` block
- **No retained frame-sized state**: an algorithm keeps no frame, and the scratch pool holds scratch buffers only
- **Cancellation inside loops**: tile, candidate and row loops check the token
- **No hidden large allocations**: lookup tables of 65,536 entries come from a pool instead of the large object heap

The scratch pool is internal to the core's calls. The frame pool is a separate, explicit object that the host owns, see the section above.

## A public API from the first release

The core's API is public from the first release that ships it (D5). A public type is a contract from that release, so the API gets a design review before it ships:

- **Layout**: one namespace per concern, for example frames, statistics, rendering, detection and preview
- **Allocation contract**: each operation documents what it allocates and who owns each returned buffer
- **Naming and parameter records**: reviewed once across all modules, not per module
- **Own package, NINA's version**: the core ships as its own NuGet package with its own API baseline; the release workflow packs it with the application version, like every other NINA package (D28)

The API is stable from the first stable release that contains it, without an experimental marking (D10). That release is version 4.0. The version 4 nightly channel is the experimentation period: the API can change between nightly builds, and the host's own use in M2 to M7 exercises it before the stable release. From version 4.0 on the API is planned to stay: additions are allowed, and a small break in a minor version is possible where a gap is found (D28, D29).

## How the core is tested

Tests for the core need no WPF dispatcher and no single-threaded apartment. Four kinds of test cover it:

- **Reference tests**: analytical cases and synthetic frames with known answers, with a stated tolerance per operation
- **Regression references**: stored outputs of the current implementation for statistics, stretch and contrast measures
- **Allocation tests**: assert the allocated bytes of an operation after warm-up
- **Benchmarks**: BenchmarkDotNet workloads per module in `NINA.Benchmark`, extending the suite from the v2 branch

## Packaging consequences of a new assembly

A new assembly has to reach users and plugin authors. Four places need an entry:

- **`NINA.sln`**: the project and its build order
- **`NINA.Setup/Product.wxs`**: a component for the DLL
- **NuGet**: a package of its own with the application version, referenced by the `NINA.Image` package
- **Signing**: the same post-build signing step that the other libraries use

No third-party license entry is needed, because the code is NINA's own.
