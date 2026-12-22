---
title: Where frame time goes in the baseline capture
tags:
  - evidence
  - performance
  - timing
area: evidence
status: active
contentType: Reference
---

# Where frame time goes in the baseline capture

Star detection occupies 71% of the 120s trace window and sets the frame rate. The save worker then waits for it, so a 0.1s exposure produces one file every 470 ms. All numbers come from the capture in [how-the-baseline-was-measured](how-the-baseline-was-measured.md).

## Wall time per stage

The table lists each stage as an interval during which any thread executes it. Stages overlap, so the percentages do not add up to 100.

| Stage | Intervals | Mean | Median | 95th percentile | Share of 120s |
| --- | ---: | ---: | ---: | ---: | ---: |
| Exposure and download | 246 | 12 ms | 12 ms | 15 ms | 3% |
| Stretch | 244 | 26 ms | 25 ms | 33 ms | 5% |
| Star detection | 246 | 347 ms | 322 ms | 440 ms | 71% |
| Prepare in total | 246 | 408 ms | 374 ms | 525 ms | 84% |
| FITS write | 244 | 99 ms | 95 ms | 119 ms | 20% |
| `ImageSaved` handlers | 249 | 307 ms | 280 ms | 421 ms | 64% |
| Image history append | 225 | 80 ms | 77 ms | 140 ms | 15% |
| Thumbnail on the UI thread | 245 | 111 ms | 92 ms | 237 ms | 23% |
| Advanced API thumbnail cache | 247 | 236 ms | 199 ms | 418 ms | 49% |

The source is `01-evidence/raw/08_stage_timeline.txt`.

## Why the frame period is 470 ms

The save worker's cycle equals the frame period. NINA's own log line for each saved file splits that cycle into two parts:

- **Waiting for prepare**: 340 ms to 436 ms in 4 sampled frames, logged as `BeforeFinalizeImageSaved`
- **Writing the file**: 95 ms to 138 ms, logged as `FinalizeSaveTime`

The wait exists because the worker awaits the prepare task before it writes (`NINA/ViewModel/ImageSaveController.cs:91`). The save queue holds 2 items by default (`SaveQueueSize` in `NINA/Properties/Settings.settings`), so the sequence stalls as soon as 2 frames wait.

## Thread time inside star detection

`StarDetection.Detect` consumes 92.4s of thread time, 376 ms per frame. Accord filters account for 88% of it:

| Method | Thread time | Per frame |
| --- | ---: | ---: |
| `CannyEdgeDetector.ProcessFilter` | 55.5s | 226 ms |
| of which `Convolution.ProcessFilter` (Gaussian blur) | 32.6s | 133 ms |
| `ResizeBicubic.ProcessFilter` | 25.9s | 105 ms |
| `ImageUtility.Convert16BppTo8Bpp` | 4.5s | 18 ms |
| `StarDetection.EstimateBackground` | 1.3s | 5 ms |

The source is `01-evidence/raw/02_cpu_nina_inclusive.txt`.

## Thread time in the FITS writer

`FITS.Write` consumes 26.8s, 109 ms per frame, and 0.6s of that is the flush to disk. The remainder is `BufferedFileStreamStrategy.WriteByteSlow`, because the writer calls `Stream.WriteByte` twice per pixel (`NINA.Image/FileFormat/FITS/FITSData.cs:27-31`). A 26 MP frame causes 52 million calls.

## What keeps the UI thread busy

The UI thread is busy for 75.4s of the 120s window, 63%. Three activities explain it:

- **Bitmap format conversion at render time**: 37.6s in `BitmapSource.get_DUCECompatiblePtr`, 153 ms per frame, reached through `VisualBrush.RenderForCyclicBrush`
- **Thumbnail creation**: 29.3s in `ThumbnailVM.AddThumbnail`, 119 ms per frame, of which 18.5s is a wait in `Monitor.Enter`
- **Waiting worker threads**: `ImageHistoryVM.AppendImageProperties` blocks a pool thread for 20.1s in total while it waits for the UI thread to insert one list item

The conversion happens because the image panel binds the full 16-bit bitmap inside a `VisualBrush` with `HighQuality` scaling (`NINA.WPF.Base/View/ImageView.xaml:213-221`). The lock that `AddThumbnail` waits for is inferred to be held by the Advanced API plugin while it encodes the same bitmap; the trace does not record lock owners.

## Plugin time on the `ImageSaved` event

One plugin dominates the handler time. Advanced API (`ninaAPI`) spends 62.5s in two `ImageWatcher.CacheThumbnail` handlers, V2 and V3, and both encode the full 26 MP bitmap with `BitmapEncoder.SaveFrame`. Its `ImagePrepared` handler waits 7.7s for a lock.

Handlers run on a separate task per frame (`NINA/ViewModel/ImageSaveController.cs:111`), so this time does not delay the save worker. It does compete for CPU and for the bitmap lock with the thumbnail code.
