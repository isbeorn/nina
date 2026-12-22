---
title: How the baseline capture was measured
tags:
  - evidence
  - method
  - dotnet-trace
area: evidence
status: active
contentType: Reference
---

# How the baseline capture was measured

One capture on 2026-12-19 supplies every measured number in this vault. It traced a Release build of NINA for 120s while a sequence took 0.1s exposures with the simulator camera, without any code added to NINA. This page records the setup, the commands and the limits of what the capture proves.

## Capture setup

The run used the application as a user runs it, with plugins loaded:

| Item | Value |
| --- | --- |
| Build | NINA 3.3.0.1074, Release, `net10.0-windows`, x64 |
| Camera | Simulator in image mode, one 26 MP mono frame (52 MB as `ushort[]`) |
| Exposure | 0.1s, light frames, saved as uncompressed FITS (49.8 MB per file) |
| Processing | Auto stretch and star detection enabled, NINA v1 detector |
| Plugins | 30 loaded, including Advanced API, Hocus Focus, Livestack and Sequencer+ |
| Trace window | 120s, 246 frames |
| Heap snapshots | Snapshot A at frame 40 (baseline count 39 plus 1 exposure, `markers.txt:4-5`), snapshot B at frame 360 (delta 320 frames) |
| Frame period | Mean 470 ms, median 471 ms, 95th percentile 606 ms, maximum 720 ms |

## Tools and the trace command

Three .NET diagnostic tools attach to the running process over EventPipe. The trace command below combines CPU sampling, thread-time sampling and verbose garbage collector (GC) events:

```powershell
dotnet-trace collect -p $ninaPid `
  --profile 'dotnet-common,dotnet-sampled-thread-time' `
  --providers 'Microsoft-Windows-DotNETRuntime:0x100003801D:5' `
  --buffersize 1024 --duration 00:00:02:00
```

The explicit runtime provider at level 5 is required. Without it the combined profiles leave the runtime provider at the informational level and the trace contains 0 allocation events.

The other two tools cover memory:

- **`dotnet-gcdump`**: one heap snapshot before the trace and one after the run went quiet (`01-evidence/raw/30_heap_diff.txt` stores the top 40 types by `DeltaKB`)
- **`dotnet-counters` and process sampler**: runtime counters as CSV and a 1s PowerShell process sampler (`process.csv`) for private bytes, working set, CPU time, handles and threads; `capture.ps1` formats numeric columns with `[System.Globalization.CultureInfo]::InvariantCulture` so non-English decimal commas never shift CSV fields

## How the analyzer turns samples into per-method numbers

A console program reads the trace with the `Microsoft.Diagnostics.Tracing.TraceEvent` library and writes text reports. The thread-time profile samples every managed thread every 1.69 ms, so each sample counts as 1.69 ms of that thread's time.

The analyzer derives four kinds of numbers:

- **Inclusive and exclusive time per method**: samples whose stack contains the method, or ends in it
- **Stage wall time**: a stage is active while any thread has one of its marker frames on the stack; gaps up to 25 ms merge into one interval
- **Allocation by owner**: each sampled allocation event is attributed to the innermost NINA or Accord frame on its stack
- **GC causes**: each `GCTriggered` event with the stack that requested the collection

The analyzer source and the capture script are stored next to this note in `01-evidence/tools`. The text reports are in `01-evidence/raw`.

## What this capture does not prove

Seven limits apply to every number derived from the capture:

- **Download and statistics are not exercised**: the simulator returns the same `IImageData` instance each frame (`NINA.WPF.Base/Model/Equipment/MyCamera/Simulator/SimulatorCamera.cs:415`), so no per-frame buffer allocation or statistics pass occurs
- **Plugins contribute to the totals**: 30 plugins ran, and one of them accounts for 58.3s of handler time
- **Only managed frames are visible**: time inside native WPF, GDI+ and the kernel appears under the last managed caller
- **Lock owners are not recorded**: the contention keyword was off, so every statement about who held a lock is inferred
- **One mono configuration**: no color camera, no live view, no autofocus run, no XISF and no compressed FITS
- **One machine and one snapshot pair**: timings are specific to the development PC, and two heap snapshots cannot separate slow growth from bounded history
- **Locale-shifted columns in `31_process_metrics.txt`**: the 2026-12-19 run predated the `InvariantCulture` fix in `capture.ps1`, so decimal commas shifted columns after integer `privateMB`; working set, CPU seconds, handle counts and thread counts from that run are unverified pending re-capture in `M0`

[open-questions](../06-open-items/open-questions.md) lists the follow-up captures that close these gaps. [m0-safety-net-and-baselines](../05-milestones/m0-safety-net-and-baselines.md) schedules them.

## Where the raw data lives

The text reports are in this vault; the binary captures are not. The 111 MB trace and the two heap dumps remain in a temporary session folder that a reboot can clear. Re-run `capture.ps1` to regenerate them.
