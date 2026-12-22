---
title: "Milestone 1: pixel core assembly and primitives"
tags:
  - milestones
  - m1
  - pixel-core
area: milestones
status: active
contentType: Reference
---

# Milestone 1: pixel core assembly and primitives

Milestone 1 creates the pixel core as a public, platform-neutral library and fills it with the building blocks that display and analysis need: frame types, the frame pool with its leases, statistics, stretch, debayer, preview downscale and scratch pooling. Its API passes a design review before the first release. No host code calls the core yet, so users of the version 4 nightly see no change. Its work items, with the checks that complete each one, are tracked in [m1-work-items](../../work-items/m1/m1-work-items.md).

## Goal and entry criteria

After `M1`, the solution contains the public `net10.0` library `NINA.PixelCore` with tested, benchmarked primitives, its own package and a place in the installer. The primitives (V09) need the reference data and benchmarks of [m0-safety-net-and-baselines](m0-safety-net-and-baselines.md) (P11); the project and the frame types (V08) need only the version 4 line. Decisions D5, D8 to D10, D25 and D28 in [decision-log](../03-decisions/decision-log.md) settle the name, the type ownership, the stability rule, frame pooling and the version.

## Deliverables

### API design review

Write the API proposal before the implementation and review it against the goals in [pixel-core](../04-target-design/pixel-core.md):

- **Namespaces and module layout**: one namespace per concern
- **Frame, buffer and layout types**: including ownership rules for every buffer an operation returns
- **Operation shape**: destination-passing signatures, parameter records, cancellation and progress
- **Numerical contract**: border handling, rounding and tolerance per operation
- **Frame pool and leases**: decision D25 sets the rule; the review settles the names and members of the pool, the lease and the scoped view, see [memory-and-buffer-ownership](../04-target-design/memory-and-buffer-ownership.md)
- **Detector contract name**: decision D27 asks for a new name; `IFrameStarDetector` is the proposal the review starts from
- **Stability**: no experimental marking; the API can change in version 4 nightly builds and is fixed at the version 4.0 stable release (D10); after that it is planned to stay, with a small break in a minor version where a gap is found (D28, D29)

The review covers the detection entry points too, although their code moves in `M2`.

### The project and its boundary

Create the project according to the rules in [pixel-core](../04-target-design/pixel-core.md):

- **Target**: `net10.0`, unsafe code allowed, nullable enabled with warnings as errors (decision CD3 in [code-health-decision-log](../../code-health/02-decisions/code-health-decision-log.md))
- **References**: none beyond the base class library
- **Visibility**: public API per D5, with its own API baseline from the first release; `InternalsVisibleTo` only for `NINA.Test` and `NINA.Benchmark`
- **Boundary test**: a test reads the assembly's references and fails on anything outside the base class library

### Frame types and pooling

Add the types every module shares:

- **Frame and layout types**: core-owned, as sketched in [pixel-core](../04-target-design/pixel-core.md)
- **Mapping in `NINA.Image`**: between `SensorType` in image metadata and the core layout type, and from the image data object to a core frame without a copy
- **Image buffer type**: 8-bit and 16-bit, 1 and 3 channels, for rendered output and previews
- **Rectangle and point value types**: so that no module needs `System.Drawing` or Accord types
- **Scratch pool**: bounded pool for small and medium buffers, with large frame-sized scratch buffers released synchronously at the end of a call (matching `experiments/star-detection-v2` peak-memory findings) instead of retained indefinitely
- **Diagnostics value**: stage timings and rented bytes per call

### Frame pool, leases and scoped views

Add the types that decision D25 needs. No host code uses them before `M4`:

- **Frame pool (`IFramePool`)**: contract in `NINA.PixelCore` for DI injection; two-phase rent returning `IWritableFrameLease<T>` (writable `Memory<T>` buffer with error-path `Dispose` and `Freeze()` into a shared read-only `IFrameLease<T>`), return on last release, a bound on free buffers kept and a trim call
- **Read-only lease (`IFrameLease<T>`)**: counted, released with `Dispose`, safe to release twice, with an optional holder label (`Lease(string? holder = null)` or `Lease<THolder>()`)
- **Scoped view**: per-delivery wrapper carrying a scope and buffer generation token so reads or `Lease()` calls after the scope ends throw instead of reviving a recycled buffer; the proposed mechanism is a memory manager per view
- **Leak diagnostics**: a `LeaseLeaked` callback hook on `IFramePool` that reports the holder label from the finalizer without ambient loggers or per-lease stack traces
- **Test build option**: a released buffer is filled with a fixed pattern

### Primitives for display and statistics

Implement 5 modules. Each has reference tests, an allocation assertion and a benchmark:

| Module | Reference |
| --- | --- |
| Statistics and histogram | Stored `ImageStatistics.Create` values from `M0`: integer values and histogram equal, floating-point values within tolerance |
| Stretch table and application | Stored stretch tables and stretched-sample hashes from `M0` for mono frames (exact integer table lookup); documented pixel and statistical tolerances for color frames after non-Accord debayering |
| Debayer | Synthetic mosaics with known planes for all layouts; current output as a regression reference within documented tolerances |
| Preview downscale | Synthetic frames with known block means |
| Depth and layout conversion | Round-trip and boundary cases |

The detection modules arrive in [m2-star-detection-in-the-pixel-core](m2-star-detection-in-the-pixel-core.md). Edge detection, line detection and contrast measures arrive in [m7-accord-imaging-fork-removal](m7-accord-imaging-fork-removal.md).

### Benchmarks

Add one BenchmarkDotNet workload per module to `NINA.Benchmark`, at 6.5 MP, 26 MP and 61 MP, with the current implementation as the comparison where one exists. Record time and allocated bytes.

### Packaging

Register the assembly in the 4 places listed in [pixel-core](../04-target-design/pixel-core.md): the solution, `NINA.Setup/Product.wxs`, a NuGet package of its own and the signing step.

## Exit gates

`M1` is complete when all 8 statements hold:

1. The API proposal is reviewed and accepted by the owner
2. Every module passes its reference tests, with the scalar and the vectorized code path
3. No module allocates frame-sized memory per call after warm-up, proven by the allocation assertions
4. The boundary test passes
5. The pixel core has its own API baseline, and a removed member fails its check
6. The installer build contains the new DLL and the application starts
7. Lease tests pass: a buffer returns to the pool after its last release and not before, a second release does nothing, and a rent after warm-up allocates no frame-sized memory
8. Misuse tests pass: a read or `Lease()` call through an expired scoped view throws, and a lease collected without a release invokes the `LeaseLeaked` callback with its holder label

Benchmark results for all modules are recorded in this note when the milestone completes.

## What changes for plugins

`M1` adds an assembly and a package and changes no existing member. A plugin author who builds for version 4 sees one new public library.

## Risks specific to this milestone

Four risks need attention:

- **Lifetime types that are hard to use correctly**: a lease that is awkward to hold or to release invites copies everywhere or leaks; the review writes the plugin-side code for 3 real uses before it accepts the shape
- **A public API that is wrong at version 4.0**: the review and the version 4 nightly period contain it; `M2` to `M6` use the API within that period
- **Statistics differences**: a reordered floating-point sum changes the last digits of mean and standard deviation; the tolerance is stated and tested, and the integer values stay exact
- **A display that looks different**: the stretch is the image a user judges a frame by; the stored tables and hashes prove that version 4 stretches a frame to the same values as 3.x
