---
title: What the capture shows about allocation, garbage collection and leaks
tags:
  - evidence
  - memory
  - gc
area: evidence
status: active
contentType: Reference
---

# What the capture shows about allocation, garbage collection and leaks

The pipeline allocates 50 MB of managed memory per frame and star detection causes 91% of it. Code requests 454 of the 702 garbage collections in the trace. The two heap snapshots show bounded growth and no leak. All numbers come from the capture in [how-the-baseline-was-measured](how-the-baseline-was-measured.md).

## Managed allocation per owner

The trace samples 12.3 GB of managed allocation in 120s. The table attributes it to the innermost NINA or Accord method on each allocating stack:

| Owner | Allocated | Main types |
| --- | ---: | --- |
| `BlobCounter.BuildObjectsMap` | 4.05 GB | `int[]` label map, 16.5 MB per frame, on the large object heap (LOH) |
| `CannyEdgeDetector.ProcessFilter` | 3.37 GB | `float[,]` gradients 2.7 GB, `byte[]` orientations 0.67 GB |
| `StarDetection.IdentifyStars` | 1.6 GB | `double[]` 591 MB, `PixelData` 535 MB, `PixelData[]` 467 MB |
| `Star.Calculate` | 0.8 GB | per-star `double[]` arrays |
| `StarDetection.EstimateBackground` | 0.74 GB | list copies and sort buffers |
| `Star.CalculateCentroid` | 0.59 GB | 4 scratch arrays per call |
| WPF inside `App.Main` | 0.6 GB | rendering and binding objects |

The source is `01-evidence/raw/11_alloc_by_first_nina_frame.txt`. The code locations are `Accord.Imaging/Blob Processing/BlobCounter.cs:188`, `Accord.Imaging/AForge.Imaging/Filters/Edge Detectors/CannyEdgeDetector.cs:202-204` and `NINA.Image/ImageAnalysis/StarDetection.cs:736`.

## Native copies that the managed numbers miss

Managed allocation excludes bitmap memory, and the prepare stage creates 5 full-frame bitmap copies per frame. For a 52 MB mono frame they total 234 MB:

1. `BitmapSource.Create` from the frame array in `ImageUtility.CreateSourceFromArray`: 52 MB
2. `CopyPixels` into a GDI+ bitmap in `ImageUtility.BitmapFromSource`, for the stretch: 52 MB
3. `BitmapSource.Create` from the stretched GDI+ bitmap in `ImageUtility.ConvertBitmap`: 52 MB
4. `CopyPixels` into a second GDI+ bitmap, for star detection: 52 MB
5. Conversion to an 8-bit bitmap in `Accord.Imaging.Image.Convert16bppTo8bpp`: 26 MB

The UI thread then converts the displayed bitmap once more at render time. A color frame uses 48-bit bitmaps, three times the size per copy; the capture did not measure that path.

## Who triggers the garbage collector

The trace records 702 collections with 12.5s of total pause. Code or WPF requests 65% of them:

| Count | Kind | Requested by | Pause |
| ---: | --- | --- | --- |
| 244 | Blocking generation 2, induced | `GC.Collect()` at `NINA/ViewModel/ImageControlVM.cs:658` | Mean 42.5 ms, maximum 57.4 ms, 10.4s in total |
| 210 | Background generation 2, induced | WPF memory pressure; 169 from `RenderTargetBitmap` in `ThumbnailVM.AddThumbnail` | Background (mean 5.0 ms, 1.04s pause total) |
| 245 | Generation 1 (`AllocSmall`) | Small-object allocation budget (244 non-concurrent, 1 foreground) | Short (1.06s pause total) |
| 3 | Generation 0 (`AllocSmall`) | Small-object allocation budget (`01-evidence/raw/20_gc.txt:3,12`) | Mean 7.5 ms, maximum 13.0 ms, 22 ms in total |

The forced collection runs once per prepared frame and pauses every managed thread, including the save worker and the UI thread. The line has no comment and dates from March 2017. The owner states the reason: the garbage collector did not clean up fast enough after image memory was released. A likely mechanism is that native bitmap memory does not count toward GC budgets.

The managed heap stays between 150 MB and 197 MB during the trace, with 55 MB to 87 MB on the LOH.

## Heap growth between the two snapshots

Snapshot A ran at frame 40 (after 1 exposure past baseline count 39, `01-evidence/raw/markers.txt:4-5`) and snapshot B ran at frame 360 (`markers.txt:9`), a delta of 320 frames. The managed heap grows by 11 MB across those 320 frames, 35 KB per frame. The checked-in top-40 excerpt in `01-evidence/raw/30_heap_diff.txt` verifies these growing per-frame history and WPF rows:

| Type | Change in instance count | Source in `30_heap_diff.txt` |
| --- | ---: | --- |
| `ImageHistoryPoint` | +320 (40 to 360) | Line 30 |
| Advanced API V3 `ImageResponse` | +325 (35 to 360) | Line 41 |
| WPF `BindingExpression` | +2,615 | Line 8 |
| WPF `TextBlock`, `Grid`, `Border` | +314, +318, +378 | Lines 17, 23, 21 |

Additional lower-byte counts recorded from the full `gcdump` session outside the saved top-40 excerpt (`AllImageStatistics` +325, `DoubleMetaDataHeader` +650, Advanced API V2 `ImageResponse` +325, `WebSocketHistoryEvent` +643, one 52 MB `ushort[]` in both snapshots, `RenderedImage` 5 to 3 and `Thumbnail` capped at 50) are not present in `01-evidence/raw/30_heap_diff.txt` and are not verified here.

## Process-level memory, handles and threads

In `01-evidence/raw/31_process_metrics.txt`, private bytes start at 910 MB, peak at 1,185 MB (1.19 GB) during the run and end at 824 MB.

The original 2026-12-19 capture ran `01-evidence/tools/capture.ps1` on a locale that formats decimals with commas, inserting extra commas into `process.csv` and shifting every column after the integer part of `privateMB` (so `ws`, `cpu`, `handles` and `threads` in `31_process_metrics.txt` reflect shifted decimal fractions and truncated values). Handle and thread counts from that run are therefore unverified pending re-capture in `M0`. `capture.ps1` now formats numeric columns with `[System.Globalization.CultureInfo]::InvariantCulture`.

## Verdict on leaks

The capture shows no leak. It shows 3 kinds of unbounded per-frame history: the image history lists, the Advanced API response history and one WPF list row per frame whose owning view is not identified. At 35 KB per frame, a night of 1,000 frames adds 35 MB.

A third snapshot and a plugin-free run would separate NINA's share from the plugin's. [open-questions](../06-open-items/open-questions.md) tracks both.
