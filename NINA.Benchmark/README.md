# NINA benchmarks

Run the offline sky-map comparison from the repository root in Release mode:

```powershell
dotnet run --project NINA.Benchmark\NINA.Benchmark.csproj -c Release -- --filter *SkyMapRenderingBenchmark*
```

`LegacyFullFrame` models the previous whole-catalogue scan, retained mutable annotations, GDI raster, and full WPF bitmap-copy path. `NewFullFrame` builds one viewport scene and draws it into a reusable WPF surface. The synthetic catalogue sizes mirror the order of magnitude of NINA's checked-in seed data.

Use `--filter *Layer*` to measure constellation/star, DSO, boundary, equatorial-grid, Alt/Az-grid, horizon scene generation, the orientation of 32 cached images and 32 changing camera-rectangle placements individually. `NewRasterOnly` isolates final image generation while `NewAltAzHorizonFullFrame` measures the complete time-dependent view. `NewAltAzDragFramePreparation` measures the normal rendering path's scene generation, cached-image projection and composition, camera-overlay projection, raster generation, grid and horizon. `NewAltAzSoftwareDragPreviewPreparation` forces WPF software rendering and measures the live interaction path that renders a 50% scratch frame and publishes a full-viewport preview surface. `NewAltAzSoftwareDragPreviewMaterialized` additionally forces a synchronous 1200x800 `RenderTargetBitmap` readback. `NewAltAzSoftwarePresentationOnly` isolates that diagnostic readback from frame preparation. `NewAltAzSoftwareFinalFrameMaterialized` measures the full-quality software frame emitted at the end of a drag. Images, bindings and visuals are constructed outside the measured operation.

Reference result from the stable job on an AMD Ryzen 9 7950X, .NET 10.0.10 and a 1200x800 viewport:

| Method | Mean | Allocated |
| --- | ---: | ---: |
| `LegacyFullFrame` | 23.150 ms | 32.25 MB |
| `NewFullFrame` | 12.415 ms | 1.56 MB |
| `NewAltAzHorizonFullFrame` | 3.367 ms | 28.82 KB |
| `NewAltAzDragFramePreparation` | 3.415 ms | 33.88 KB |
| `NewAltAzDragFrameMaterialized` | 20.395 ms | 36.48 KB |

In this comparison `NewFullFrame` is 1.86 times faster than `LegacyFullFrame` and uses 95.2% less managed memory. Preparation and WPF materialization are separate measurements so changes to scene and raster work can be distinguished from presentation cost. The observer snapshot, patterned images, binding, visual and render target are prepared outside each measured operation.

Software-only interaction release gate on the same AMD Ryzen 9 7950X, .NET 10.0.11, .NET SDK 10.0.400 and a 1200x800 viewport:

| Method | Mean | Allocated |
| --- | ---: | ---: |
| Previous retained-WPF materialized frame | 19.512 ms | 36.55 KB |
| `NewAltAzSoftwareDragPreviewPreparation` | 4.161 ms | 37.92 KB |
| `NewAltAzSoftwareDragPreviewMaterialized` | 5.762 ms | 38.31 KB |
| `NewAltAzSoftwarePresentationOnly` | 1.485 ms | 1.45 KB |
| `NewAltAzSoftwareFinalFrameMaterialized` | 5.312 ms | 38.19 KB |

The materialized software drag preview must remain below 16.67 ms on this machine to preserve a 60 FPS interaction budget. Production drag invalidations are coalesced to one preview per 60 Hz interval in both WPF rendering modes so mouse input cannot build a backlog of frames. The preparation and presentation-only cases keep regressions in either half of the path easy to identify.

BenchmarkDotNet is an MIT-licensed development-only dependency of `NINA.Benchmark`; it is not included in NINA's application or installer output.

## Target Crossing Prediction

Build with the repository's [.NET environment setup](../.agents/skills/nina-repository/references/testing-map.md#command-setup), then run from the solution root:

```powershell
dotnet build NINA.Benchmark/NINA.Benchmark.csproj -c Release --no-restore -m:1 `
    -p:UseSharedCompilation=false -p:GeneratePackageOnBuild=false -p:RunPostBuildEvent=Never
dotnet run --project NINA.Benchmark/NINA.Benchmark.csproj -c Release --no-build --no-restore -- `
    --target-diagnostics TestResults/target-prediction/diagnostics.json
dotnet run --project NINA.Benchmark/NINA.Benchmark.csproj -c Release --no-build --no-restore -- `
    --filter '*TargetPrediction*Benchmark*' --artifacts TestResults/target-prediction/BenchmarkDotNet.Artifacts
```

The job uses one launch, three warm-up iterations and eight measured iterations, with managed-memory diagnostics and a median column. Its generated builds disable compiler sharing, package creation and post-build events. Keep CPU-heavy builds and tests idle during measurement. Raw logs, CSV/JSON reports and the coordinate-evaluation diagnostic remain under ignored `TestResults/target-prediction`.

The legacy fixture is copied from the actual `ItemUtility` at `7359a0be18e234ab056c0029c424b6b5364f103a`. It retains rise/meridian bounds, the 1/5/10 minute sampling intervals, horizon rounding and retained predicted times between updates. Its only behavioral setup differences are a deterministic captured clock, counted coordinate transformations and suppressed logging. The production methods call `WaitLoopData.CalculateTargetExpectedTime` directly. Cold benchmarks bind the private cache writer once during setup; measured resets use that delegate without reflection. Both use the same synthetic zero UT1-UTC seed through the existing EOP database/cache path and packaged x64 native DLLs.

Cold methods clear the predicted event while retaining input construction outside measurement. Flat and ordinary terrain horizons include events five minutes and three hours ahead. Other cases cover 720 terrain segments, a narrow visibility window and a circumpolar target. `CachedUpdate` measures one update five seconds after a primed prediction. `Repeated36` measures 36 updates at five-second intervals, including the first cold result and 35 cache hits within the approved 300-second lifetime. Time and allocation for `Repeated36` are totals for the sequence, not per-update values.

Every start timestamp is pinned to the retained `initial-bounded-solver-diagnostics.json` snapshot, including both ordinary-horizon leads. Narrow-window geometry uses the same pinned flat-crossing reference timestamp and the public full coordinate transform. Workload construction never calls the production crossing solver, so changing its accuracy cannot move a workload or alter the legacy sampling count. Start and returned-event predicates are also checked through the full transform.

The adapter cost excludes generated expression getter/offset synchronization, instruction execution and scheduler overhead. Reading an unchanged offset no longer performs a coordinate transform, so repeated expression updates do not hide another production coordinate sample. Changing an offset still refreshes the horizon immediately. Production evaluation counts come from its returned diagnostic; legacy counts include its current-state, analytic-bound and custom-horizon coordinate transformations. The diagnostics record legacy success, qualifying-predicate status and event timestamps so an unresolved `--` result cannot be treated as a speedup. Functional and first-crossing accuracy tests remain in `NINA.Test`.

The accepted targets are at least 90% fewer coordinate evaluations over repeated ordinary-custom-horizon updates and at most 20% median cold-time regression for both flat and ordinary horizons. The near and far workloads must be assessed separately; a cheap failed legacy prediction is reported as a failure rather than a valid speed comparison.

Final reference comparison on 2026-10-08: AMD Ryzen 9 7950X, Windows 11 10.0.26200.9457, .NET SDK 10.0.401 and runtime 10.0.12, x64. Within its bounded search budget, the production contract allows up to 10 seconds of prediction error and detects qualifying windows lasting at least 10 seconds; budget exhaustion returns `Exhausted`. See the [owning astrometry contract](../NINA.Astrometry/ARCHITECTURE.md#fixed-target-crossings) for its limits. All 22 BenchmarkDotNet cases completed successfully with the unchanged captured workload and approved 300-second cache lifetime.

| Cold workload | Legacy median, us | Production median, us | Median change | Legacy allocated, B | Production allocated, B |
| --- | ---: | ---: | ---: | ---: | ---: |
| Flat, five-minute lead | 170.4 | 176.8 | +3.8% | 1704 | 392 |
| Flat, three-hour lead | 597.5 | 172.7 | -71.1% | 4728 | 392 |
| Ordinary terrain, five-minute lead | 312.9 | 266.9 | -14.7% | 2712 | 456 |
| Ordinary terrain, three-hour lead | 659.5 | 491.8 | -25.4% | 5400 | 616 |

All four flat/ordinary cold workloads pass the at-most-20% median regression target. The percentages above use measured medians; BenchmarkDotNet's default Ratio column compares means.

| Update workload | Legacy median, us | Production median, us | Legacy allocated, B | Production allocated, B |
| --- | ---: | ---: | ---: | ---: |
| Cached update, near | 652.78 | 43.70 | 5368 | 264 |
| Cached update, far | 684.03 | 44.47 | 5344 | 264 |
| 36 updates, near | 19701.86 | 1763.12 | 167280 | 10224 |
| 36 updates, far | 23450.33 | 2065.43 | 192440 | 10472 |

The complete repeated sequences reduce median time by 91.05% near and 91.19% far, with managed allocation reduced by 93.89% and 94.56% respectively. They each include one cold calculation and 35 cache hits; the near cold calculation takes 6 coordinate evaluations and the far calculation takes 11. A cached update takes 1 evaluation versus legacy's 15.

| Repeated workload | Legacy evaluations | Production evaluations | Reduction | Mandatory 90% target |
| --- | ---: | ---: | ---: | --- |
| 36 updates, near | 460 | 41 | 91.09% | Pass |
| 36 updates, far | 540 | 46 | 91.48% | Pass |

With 35 cache hits, these unchanged workloads permit at most 11 evaluations for the initial cold calculation near and 19 far. Both pass the mandatory count target, including their initial calculation.

| Difficult cold workload | Legacy median, us | Production median, us | Legacy allocated, B | Production allocated, B | Legacy / production evaluations |
| --- | ---: | ---: | ---: | ---: | ---: |
| Dense terrain | 321.9 | 1374.7 | 2712 | 936 | 7 / 21 |
| Circumpolar | 3872.0 | 5547.2 | 28920 | 4200 | 85 / 123 |
| Narrow visibility window | 3310.3 | 613.2 | 25584 | 680 | 75 / 13 |

Dense and circumpolar cold calculations are 4.27 and 1.43 times the legacy median respectively, with lower managed allocation. These difficult workloads are separate from the flat/ordinary cold acceptance target. Legacy returns an unresolved result for the narrow window while production returns a qualifying event, so its raw costs do not establish a valid speedup. All seven production scenarios returned qualifying events, checked independently through the full coordinate transform.

The final diagnostic is retained as `TestResults/target-prediction/final-diagnostics.json`; full timing reports and console output remain beside it. The historical `initial-bounded-solver-diagnostics.json` preserves the earlier 60-second-cache results: 69.13% and 68.52% fewer repeated evaluations, both below the mandatory target. Its pinned timestamps and geometry were reused without shifting starts or changing the measurement window for the final comparison.

## Optional Horizon Files

`HorizonFilePredictionBenchmark` measures supplied horizon files separately from the ordinary `*TargetPrediction*Benchmark*` filter. Set `NINA_TARGET_HORIZON_FILES` to absolute paths separated by the platform path separator (a semicolon on Windows). Input files and personal paths are not checked in. Run from the solution root after the normal Release build and .NET environment setup:

```powershell
$env:NINA_TARGET_HORIZON_FILES = (Resolve-Path $firstHorizon).Path + ';' + (Resolve-Path $secondHorizon).Path
dotnet run --project NINA.Benchmark/NINA.Benchmark.csproj -c Release --no-build -- --horizon-file-diagnostics TestResults/target-prediction/glasberg/diagnostics.json
dotnet run --project NINA.Benchmark/NINA.Benchmark.csproj -c Release --no-build -- --filter '*HorizonFilePredictionBenchmark*' --artifacts TestResults/target-prediction/glasberg/BenchmarkDotNet.Artifacts
```

The fixture assumes latitude 47 degrees north, longitude 8 degrees east, elevation 450 m, J2000 RA 20 degrees, declination 20 degrees and zero horizon offset. These are comparison assumptions, not metadata read from a file. Two files produce 16 cases: five-minute and three-hour leads, each with legacy/production cold and 36-update measurements. Updates occur every five seconds with an initially empty cache and the production 300-second cache lifetime.

Setup uses the existing horizon parser, including its comma/space handling and header warning. The first rising transition after the fixed UTC seed is located through public full coordinate transformations sampled every second and refined to one millisecond. Each actual lead start receives another independent first-window scan so an earlier opening is not skipped. Setup rejects inaccurate or nonqualifying production predictions. Parsing, reference scanning and input hashing are outside timing. The scan is a workload reference, not a proof that arbitrary subsecond windows cannot occur.

Diagnostics retain input SHA-256, vertex counts, altitude ranges, steep segments, independently refined window boundaries and every legacy/production event with its qualifying status, error and evaluation count. A separate declination-60 diagnostic exercises different geometry on the first file without expanding the timed case count. Treat timings as a valid cost comparison only when both predictions qualify in the independently identified first window; legacy lateness remains visible. Raw reports, console output and diagnostics stay in ignored `TestResults/target-prediction/glasberg`.

## Published Application Startup

Run these commands from the solution root in PowerShell 7 using the repository's [.NET environment setup](../.agents/skills/nina-repository/references/testing-map.md#command-setup). Each publish destination must be empty.

```powershell
./.github/scripts/publish-application.ps1 -Mode Baseline -OutputDirectory TestResults/readytorun/baseline
./.github/scripts/publish-application.ps1 -Mode ReadyToRun -OutputDirectory TestResults/readytorun/readytorun
./.github/scripts/publish-application.ps1 -Mode ReadyToRunComposite -OutputDirectory TestResults/readytorun/composite
./NINA.Benchmark/Measure-Startup.ps1 `
    -BaselineDirectory TestResults/readytorun/baseline `
    -ReadyToRunDirectory TestResults/readytorun/readytorun `
    -CompositeDirectory TestResults/readytorun/composite `
    -SeedDirectory TestResults/readytorun/seed `
    -OutputDirectory TestResults/readytorun/measurements -Iterations 12
```

Prepare the seed directory with a copy of `NINA.sqlite` and a `Profiles` directory containing one benchmark profile with no automatic device connections. Do not point it at live user storage. Each launch receives its own copy of the seed. The probe redirects application storage, uses in-memory application settings, suppresses the update check and moves the 1280x800 window off screen. It exits at the first rendered main window. Background operations may still be running at that point.

The runner warms each variant once, then rotates all six launch orders across the measured rounds. No build or other CPU-heavy work should run during the measured series. `startup.csv` retains every observation, including warm-ups with iteration zero; `summary.json` excludes those warm-ups. Per-launch JSON files, logs and isolated state directories are retained for diagnosis.

This measures new-process startup with warm filesystem caches. It does not measure startup after reboot, hardware connection, third-party plugin workloads or steady-state image processing. JIT compilation time is accumulated across JIT threads and must not be subtracted directly from wall time. Working set and private bytes are snapshots at first render, not peak or steady-state memory. The installed NINA application is not replaced. ReadyToRun is intended to reduce startup JIT work; tiered compilation remains enabled so hot methods can still receive optimized JIT code. See Microsoft's [ReadyToRun documentation](https://learn.microsoft.com/en-us/dotnet/core/deploying/ready-to-run).

Reference comparison on 2026-09-30: NINA 3.3.0.1062, AMD Ryzen 9 7950X, Windows 11 Pro 10.0.26200, .NET SDK 10.0.401 and runtime 10.0.12. All three variants used the same optimized Release source, self-contained `win-x64`, one default profile, the same copied database and no external plugins in the timed workload. Twelve measured launches per variant followed one warm-up each.

| Metric | Baseline | ReadyToRun | Composite ReadyToRun |
| --- | ---: | ---: | ---: |
| Median first render | 2667.1 ms | 2020.6 ms | 1782.8 ms |
| Startup reduction | - | 24.2% | 33.2% |
| Observed startup range | 2583.5-2764.6 ms | 1928.5-2119.1 ms | 1724.4-1944.5 ms |
| Median process CPU | 4523.4 ms | 3523.4 ms | 3000.0 ms |
| Median JIT compilation time | 1617.9 ms | 661.1 ms | 432.3 ms |
| Median working set at first render | 340.7 MiB | 337.1 MiB | 338.1 MiB |
| Median private bytes at first render | 381.8 MiB | 384.9 MiB | 384.5 MiB |
| Published bytes excluding PDBs and documentation | 476.4 MiB | 537.2 MiB | 594.6 MiB |
| Compressed unsigned MSI including documentation | 166.7 MiB | 190.3 MiB | 203.2 MiB |

Composite saves another 237.8 ms over ordinary ReadyToRun in this workload, with another 57.4 MiB of published payload and 12.9 MiB of compressed MSI. Keep both available for experiments rather than assuming that this machine's warm-cache results apply to cold disk reads or all plugin combinations. Neither result demonstrates a steady-state imaging speedup.

Releases use `Baseline` because ReadyToRun rewrites third-party assemblies and strips their vendor signatures. A shorter check on 2026-12-28 (NINA 3.3.0.1075, same machine in normal use, six measured launches per variant) also compared ReadyToRun restricted to the assemblies built from this repository. Median first render was 3858 ms for baseline, 3876 ms for the restricted variant and 2992 ms for ordinary ReadyToRun, with published payloads of 480.5 MiB, 489.1 MiB and 541.6 MiB. The restricted variant kept the vendor signatures but showed no measurable startup gain.

The local check also loaded and initialized a synthetic external MEF plugin in all three variants, built all three MSIs and compared extracted runtime files with their published SHA-256 hashes for ordinary and composite ReadyToRun. This verifies package selection and basic extension loading; it does not replace production certificate signing, installer upgrade tests or hardware testing. Installer builds retain the existing WiX deprecation, file metadata and same-version upgrade warnings. Local raw measurements and package checks are retained under `TestResults/readytorun`.

## Image Pipeline

Two tools share one catalogue of stages. The BenchmarkDotNet classes measure speed and managed allocations. The probe proves identical results with fingerprints and reports native memory peaks, which BenchmarkDotNet cannot do. Take published timings from BenchmarkDotNet only: the timings of the probe are meant for a quick look while developing.

### Speed

Publish both builds, for example from two worktrees, with the repository's [.NET environment setup](../.agents/skills/nina-repository/references/testing-map.md#command-setup). Any commit works that contains this project. Then run the comparison from the solution root of the newer source:

```powershell
dotnet publish NINA.Benchmark/NINA.Benchmark.csproj -c Release --no-restore `
    -p:UseSharedCompilation=false -p:GeneratePackageOnBuild=false -p:RunPostBuildEvent=Never `
    -o TestResults/image-pipeline/bin/current
./NINA.Benchmark/Compare-ImagePipeline.ps1 -Corpus $corpus `
    -Baseline TestResults/image-pipeline/bin/baseline -Current TestResults/image-pipeline/bin/current
```

`ImagePipelineFrameBenchmark` measures `end-to-end/frame`, the default application flow of one exposure, for a mono, a color and a dark frame in about 10 minutes. `ImagePipelineStageBenchmark` measures the main stages in about 6 minutes. `-Filter '*FrameBenchmark*'` or `-Filter '*StageBenchmark*'` selects one of them, `-Frames`, `-Stages` and `-Setups` replace the default combinations. Without `-Baseline` and `-Current` the script measures the current source alone. The tables and the JSON files with every single measurement end up in `TestResults/image-pipeline/benchmark/results`.

Every build and processor setup is a job of its own, and both builds of a setup share one table with the older one as baseline. For each build, BenchmarkDotNet compiles the image pipeline code of this project against the assemblies in the published directory (`NinaBuildDirectory` in the project file). Before a process measures anything, it compares its NINA and Accord assemblies with that directory and checks its processors and AVX. A mismatch stops the job. The `Build` column shows the first digits of the SHA-256 value of `NINA.Image.dll`.

`LowPower` uses two physical cores and `DOTNET_EnableAVX=0`, `Normal` uses eight logical processors with all instruction sets. The [limits of the low power mode](#identical-results-and-native-memory) apply here as well.

How the measurement avoids common errors:

- Every iteration is one call. Images create values such as the statistics and the color channels on first use and keep them, so a second call with the same image would be cheaper than any call in the application. The setup of each iteration therefore copies the pixels into a new image and processes it up to the measured stage. A complete frame starts from a new pixel array. Loading starts from a file that is in the file cache of Windows.
- BenchmarkDotNet consumes the returned result. Complete frames keep the previous result alive until the next one is ready, as the application does.
- Complete frames include the garbage collection after each frame and follow each other without a further one. Single stages start after a garbage collection.
- Loading the corpus file, copies, preceding stages and deleting saved files are not part of the measured time.
- Every job starts several processes. Each one makes at least 12 calls to warm up, because the runtime replaces code with faster versions during that time, then measures 10 to 20 calls until the error is small enough. Frames of noise take seconds in builds before the faster star detection, so the baseline only gets three calls in each of two processes for them.
- The two builds of a pair run directly after each other. BenchmarkDotNet keeps the power plan of the PC.

`Error` is half of the 99.9% confidence interval over all calls of one run. It does not cover the difference between processes and between runs: on a desktop with other work, the same stage took 49 ms in one run and 42 ms in another, and some stages that write files settle at a different time in every process. Compare ratios, and repeat a comparison before trusting a difference below 10%. Stage times do not add up to the time of a frame: builds move work between stages, for example from debayering to the stretch, which is why both are one stage here.

Reference results from 2026-12-28, develop 217bd4c91 compared with the state after the image processing, camera download and image file changes of version 3.3, on a Ryzen 9 7950X with Windows 11, .NET 10.0.16 and the power plan High performance, without other work on the PC. Times are medians, memory is the managed allocation of one call. The baseline of `save-xisf/none` on LowPower has two groups of times, 30 ms in one process and 75 ms in the other, so its mean would describe neither.

| Setup | Complete frame | Baseline | Current | Ratio | Allocated |
| --- | --- | ---: | ---: | ---: | ---: |
| LowPower | Mono, 26 MP | 760 ms | 104 ms | 0.14 | 420 to 1.3 MB |
| LowPower | Color, 12 MP | 596 ms | 96 ms | 0.16 | 398 to 25 MB |
| LowPower | Dark, 26 MP | 5822 ms | 131 ms | 0.02 | 6807 to 2.6 MB |
| Normal | Mono, 26 MP | 757 ms | 102 ms | 0.13 | 420 to 1.3 MB |
| Normal | Color, 12 MP | 533 ms | 81 ms | 0.15 | 398 to 28 MB |
| Normal | Dark, 26 MP | 5999 ms | 131 ms | 0.02 | 6807 to 2.6 MB |

| Stage | Frame | LowPower | Ratio | Normal | Ratio |
| --- | --- | ---: | ---: | ---: | ---: |
| `statistics/create` | Mono | 26.2 to 6.1 ms | 0.23 | 25.9 to 6.1 ms | 0.23 |
| `render/stretch` | Mono | 22.0 to 18.3 ms | 0.83 | 23.2 to 18.4 ms | 0.79 |
| `render/debayer-stretch` | Color | 143 to 44 ms | 0.31 | 83 to 29 ms | 0.35 |
| `detect/high-none` | Mono | 473 to 28 ms | 0.06 | 469 to 26 ms | 0.05 |
| `detect/high-none` | Color | 302 to 21 ms | 0.07 | 302 to 20 ms | 0.07 |
| `save-fits/legacy` | Mono | 120 to 13 ms | 0.11 | 114 to 14 ms | 0.12 |
| `save-xisf/none` | Mono | 75 to 11 ms | 0.14 | 76 to 11 ms | 0.14 |
| `save-xisf/lz4-shuffle` | Mono | 81 to 40 ms | 0.50 | 79 to 40 ms | 0.50 |
| `load/xisf` | Mono | 9.9 to 6.9 ms | 0.69 | 9.7 to 6.5 ms | 0.67 |

These numbers do not cover the first frames after a start, the display in the image panel, the download from a camera, files that are not in the file cache and the speed of a real low power processor.

### Identical Results And Native Memory

The image pipeline probe drives the public imaging APIs from file loading and exposure conversion through rendering, star detection and annotation to every save format. It measures each stage and fingerprints its output, so two builds of the production code can be compared for speed, memory and identical results. Publish each build with the repository's [.NET environment setup](../.agents/skills/nina-repository/references/testing-map.md#command-setup), then run from the solution root:

```powershell
dotnet publish NINA.Benchmark/NINA.Benchmark.csproj -c Release --no-restore `
    -p:UseSharedCompilation=false -p:GeneratePackageOnBuild=false -p:RunPostBuildEvent=Never `
    -o TestResults/image-pipeline/bin/current
./NINA.Benchmark/Measure-ImagePipeline.ps1 -Corpus $corpus `
    -A TestResults/image-pipeline/bin/baseline -B TestResults/image-pipeline/bin/current `
    -Images 'mono.fits;color.xisf' -Stages 'end-to-end;detect;save-fits,save-tiff' `
    -OutputDirectory TestResults/image-pipeline/timing
./NINA.Benchmark/Measure-ImagePipeline.ps1 -Corpus $corpus -Fingerprint `
    -A TestResults/image-pipeline/bin/baseline -B TestResults/image-pipeline/bin/current `
    -OutputDirectory TestResults/image-pipeline/fingerprints
```

`$corpus` is a directory with FITS, XISF, TIFF or CR2 camera frames. Frames are not checked in, and the default image list of the script names the files of the reference corpus. `NINA.Benchmark.exe --image-pipeline` without further arguments prints the image modifiers, stage groups and options of a single process. Modifiers derive 61 MP, odd-sized, GRBG/GBRG and synthetic color frames in memory.

A full fingerprint run takes about an hour per build. `-Reference` compares a build with the results of an earlier run instead of repeating it, and `-Images` and `-Stages` restrict the comparison to what a change can affect.

Exit code 0 means identical output and 1 means that star measurements deviate within the tolerance while count, order and bounding boxes match. Any other difference in pixels, statistics or file bytes returns 2. Fingerprints exclude the XISF creation time and the dates and checksum value that cfitsio writes, but a wrong checksum is reported.

The default `LowPower` mode approximates an Intel J4005 with two physical cores and `DOTNET_EnableAVX=0`. This setting only affects managed code: GDI+, WIC, cfitsio and the C runtime keep using AVX. Clock speed, caches and memory bandwidth are not emulated either, so compare ratios and not absolute times. Builds alternate within every round and each process handles one image and stage group. `spread %` is the range of the round medians. Wall time varies by up to 50% between processes on a busy desktop, so use at least three rounds and repeat a comparison before trusting a difference below 10%.

`first ms` is the first call in a fresh process and includes JIT compilation. `+private MB` is the peak growth during one call and includes native bitmap memory that the managed counters miss. `end-to-end/frame` follows the application including the garbage collection after every frame; `-ProbeArguments '--no-frame-gc'` leaves that out.
