---
title: Who owns pixel memory and when it is released
tags:
  - target-design
  - memory
  - gc
  - ownership
area: target-design
status: active
contentType: Conceptual
---

# Who owns pixel memory and when it is released

Frame buffers come from a pool and are held through leases, scratch memory belongs to the call that rents it and a rendered buffer belongs to the consumer that asked for it. No contract creates a bitmap. A consumer may read a frame's samples while its handler runs; to keep them longer it takes a lease or copies. Decision D25 in [decision-log](../03-decisions/decision-log.md) makes the pool and the leases part of version 4.0. With these rules the per-frame native copies and the per-exposure frame allocation disappear, and the forced garbage collection after each frame has no remaining purpose. This note is the design for cause 2 in [structural-causes](../02-current-state/structural-causes.md). Type names and numbers in it are proposed unless a decision is cited.

## The three kinds of pixel memory

Each kind has one owner and one release point:

| Kind | Owner | Created | Released |
| --- | --- | --- | --- |
| Frame samples | The frame pool; holders keep a buffer through leases | Rented once per exposure by the driver path | Back to the pool when the last lease is released |
| Scratch buffers | The pixel core call that rents them | Per call, from the scratch pool | In the call's `finally` block |
| Rendered buffers | The consumer that called the render operation; the panel for its viewport | On request | By their owner; the panel replaces its buffer with each render |

The preview buffer on event arguments is a rendered buffer that the pipeline owns for the life of the frame's events.

## The lifetime rule for frame samples

In 3.x, `IImageArray.FlatArray` returns the array itself to any plugin, and no contract limits how long a plugin keeps it. That silence ruled out reuse: handing an array to the next exposure while a plugin still reads it would corrupt that plugin's data.

Version 4 states the rule (decision D25). It has 4 parts:

- **Valid during the handler**: a consumer may read a frame's samples while its handler runs; async event contracts await the returned `Task` before closing the scope, whereas any synchronous `EventHandler<T>` subscriber that needs samples past synchronous return must call `Lease()` before awaiting or offloading
- **Keeping a frame takes a lease**: a consumer that needs the samples for longer takes a lease on the frame and releases it when done
- **Copying is always allowed**: a consumer that wants no lifetime to manage copies what it needs inside the handler
- **Read-only access**: contracts hand out read-only memory; a consumer that changes samples works on its own copy

## Leases and the frame pool

Three pixel core types express the rule: a writable rent handle for the producer, a read-only shared lease for consumers and the `IFramePool` contract. The shapes are a sketch for the API review in [m1-pixel-core-assembly-and-primitives](../05-milestones/m1-pixel-core-assembly-and-primitives.md):

```csharp
// Proposed shapes, settled in the M1 API review
public interface IWritableFrameLease<T> : IDisposable where T : unmanaged {
    Memory<T> Buffer { get; }          // writable until Freeze or Dispose
    IFrameLease<T> Freeze();           // hands over read-only shared lease
}

public interface IFrameLease<T> : IDisposable where T : unmanaged {
    Frame<T> Frame { get; }            // readable until Dispose
}

public interface IFramePool {
    IWritableFrameLease<T> Rent<T>(FrameLayout layout) where T : unmanaged;
    event Action<FrameLeaseLeakEventArgs>? LeaseLeaked;
}

// On the scoped image data wrapper that event arguments expose
// T has to match the sample format of the frame
SampleFormat Format { get; }
IFrameLease<T> Lease<T>(string? holder = null)
    where T : unmanaged;
```

Seven rules apply to these types:

- **Sample format in the contract**: `Lease<T>` fails with an exception when `T` is not the format of the frame. A 32-bit frame is then a new format and not a new member, which matters because plugins compile against this contract
- **Two-phase rent**: a driver or decoder rents an `IWritableFrameLease<T>` and writes samples into `Buffer`; if capture or decode fails, `Dispose` returns the buffer to the pool; on success, `Freeze()` invalidates the writable handle and returns the initial read-only `IFrameLease<T>`
- **Counted holders**: every read-only lease is one holder; the buffer returns to the pool when the last lease is released
- **Independent leases**: releasing one lease never affects another holder
- **Release is `Dispose`**: a second `Dispose` on the same lease does nothing
- **DI-injected pool**: the `IFramePool` contract lives in `NINA.PixelCore`, and the registration method of `NINA.Application`, which `NINA.Composition` takes over in H7 (decision HD17 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md)), injects one shared pool instance into the pipeline, `NINA.Equipment` and core driver plugins rather than burying it in the `NINA` shell; pixel core algorithms never keep a frame, see [pixel-core](pixel-core.md)
- **One contract for every frame**: a frame whose buffer did not come from the pool has a lease too; releasing it lets the buffer go to the garbage collector

## Who holds a lease in the host

Every host component that keeps a frame beyond one call holds its own lease:

| Holder | From | Until |
| --- | --- | --- |
| Frame pipeline | The driver path hands over the frame | The frame's last stage has run |
| Save queue entry | The save request | The file is written and the `ImageSaved` events are queued |
| `ImageSaved` queue entry, one per subscriber | The event is queued | The handler returned, or the event was dropped at the queue limit |
| Analysis and rendering | The stage starts | The stage has its result |
| Plate solve follower | `BeforeImageSaved` hands over the frame, because its solve outlives the handler (`NINA.Sequencer/Trigger/Platesolving/PlatesolvingImageFollower.cs:88-89`) | The solve ended |
| Snapshot, autofocus and flat routines | The capture returns the frame | The routine has its result |
| Image panel | The frame is shown | Another frame replaces it or the panel closes |

Statistics are calculated before the pipeline releases its lease, so a late reader of `IImageData.Statistics` gets a value and does not touch the samples. The panel's lease is what lets the viewport render any region of the frame on screen at a later time, see [display-and-ui-thread](display-and-ui-thread.md). A dropped `ImageSaved` event releases its lease at once, so the queue limit of decision D18 is also a limit on held frames.

## What happens when a consumer gets it wrong

Three mistakes are possible, and each has a defined outcome:

| Mistake | Outcome | How it is noticed |
| --- | --- | --- |
| Reading samples or calling `Lease()` after the handler returned, without a lease | The call fails with an exception | At once, in the consumer's own code |
| A lease that is never released | The buffer is not reused; the garbage collector reclaims it when the lease is unreachable, and the pool allocates a fresh buffer | `IFramePool.LeaseLeaked` callback logs the holder name or type |
| A lease that is held for a long time | The pool allocates fresh buffers meanwhile; memory grows with the number of held frames | A warning and a notification when one holder has more than a set number of leases |

The first outcome is the important one. Without a check, a consumer that reads a released frame sees the next exposure's samples, in science data, without an error. The design therefore does not hand out the array or one shared mutable view:

- **Per-delivery scoped views**: each subscriber delivery receives its own scoped view wrapper around the frame, not one shared mutable view on `IImageData`; when that delivery's scope ends, that wrapper switches off without affecting other active deliveries
- **Generation-guarded `Lease()`**: each scoped view carries a scope and buffer generation token; calling `Lease()` on an expired view or a stale `IImageData` reference throws instead of reviving a recycled buffer
- **Async delegates instead of `async void`**: event contracts that hand out scoped frame views use an async delegate (`Func<object, ImageSavedEventArgs, Task>` or an async registration API) so the dispatcher awaits the returned task before ending the scope; fire-and-forget `EventHandler<T>` with `async void` returns at the first `await` and closes the scope early, so any synchronous `EventHandler<T>` subscriber that awaits or offloads work must call `Lease()` synchronously before yielding
- **A failing read instead of a wrong one**: asking a switched-off view for its samples throws; the proposed mechanism is a memory manager per view, so the check runs wherever a span is taken
- **Diagnostic leak hook without ambient logging**: `Lease(string? holder = null)` records a caller-supplied holder label, and the finalizer invokes a diagnostic callback hook on `IFramePool` rather than touching an ambient logger or capturing a stack trace per lease
- **Poisoned buffers in test builds**: a released buffer is filled with a fixed pattern, which exposes code that kept a raw pointer past its scope

A leaked lease degrades to the allocation behavior of 3.x and never to wrong data. The number of leases that triggers the warning is set in [m4-frame-pipeline-and-save-decoupling](../05-milestones/m4-frame-pipeline-and-save-decoupling.md).

## How the pool is sized

The pool is bounded in what it keeps, not in what it hands out:

- **Keyed by size and sample format**: a session uses one frame geometry at a time; when binning, a subframe or the camera changes it, free buffers of the old size are dropped
- **Free buffers kept**: at most the host's steady-state need, which is 2 frames for capture overlap, `SaveQueueSize` frames in the save queue and 1 for the panel; 5 buffers with the default queue size
- **Idle trim**: free buffers are released after a period without a rent and when the camera disconnects; at exposure times of minutes the pool is empty between frames and costs nothing
- **Rents never fail**: when no free buffer exists, the pool allocates one; a returned buffer beyond the kept number goes to the garbage collector

At 26 MP mono the kept buffers are at most 260 MB while frames arrive fast, the same memory the pipeline holds live in that situation. The idle period is set in [m4-frame-pipeline-and-save-decoupling](../05-milestones/m4-frame-pipeline-and-save-decoupling.md).

## Which driver paths rent from the pool

A driver path can rent when NINA allocates the frame array, which [camera-buffer-paths](../02-current-state/camera-buffer-paths.md) shows for most families:

- **Native families that fill an array NINA allocates**: the rent replaces the allocation; the software development kit (SDK) fills the pooled buffer
- **ASCOM and Alpaca**: the driver returns its own two-dimensional array; the transposed 16-bit destination is rented
- **Raw-file cameras**: the decoded sample buffer is rented; the file bytes are not frame samples
- **Simulator**: random and directory modes rent; the cached image mode holds one lease for the session

A path that is not converted keeps working with an unpooled lease. Conversion is per family and needs a check on real hardware, because the SDK writes into the buffer. The headless plan moves vendor drivers into core plugins (decision HD16 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md)); they rent through the same call.

## What is pooled as scratch

Scratch memory uses bounded pooling inside the pixel core, aligned with the peak-memory findings of `experiments/star-detection-v2`:

- **Detection pyramid and tile scratch**: downsampled pyramid planes, tile background grids and candidate buffers used by NINA v2; large frame-sized scratch buffers are released synchronously at the end of a call (or capped to a small working bound) instead of retained indefinitely across calls
- **Lookup tables**: the 65,536-entry stretch table and the statistics histogram, which today allocate 128 KB and 256 KB per call on the large object heap
- **Block buffers**: the FITS writer's conversion block
- **Per-star buffers**: measurement apertures, through `ArrayPool<T>` as NINA v2 already does

Small and medium scratch buffers reuse pooled arrays across calls; large frame-sized scratch allocations stay bounded and release when the call finishes so private working memory does not stay inflated between exposures.

## Memory per frame, in 3.x and in the target design

The table compares what one 52 MB mono frame causes. The 3.x numbers are derived from the code path in [allocation-gc-and-heap-findings](../01-evidence/allocation-gc-and-heap-findings.md); the target numbers are design bounds, not measurements.

| Item | 3.x | Target |
| --- | ---: | ---: |
| Frame array | 52 MB allocated per exposure | Rented; 0 MB allocated after warm-up on a pooled path |
| Full-frame bitmap copies in prepare | 234 MB | 0 MB |
| Managed allocation in the pipeline | 50 MB, 91% of it in detection | Bounded scratch reused or released per call |
| Display image | 52 MB, converted again at render time | Viewport `Bgr32` or `Pbgra32` render, 11.6 MB for a 2084 x 1392 proxy (26.1 MB at 3126 x 2088) |
| Event preview | None; handlers receive the full bitmap | One 8-bit buffer at preview size |
| Full-resolution stretched image | Always | Only when a consumer calls the render operation |

The copies disappear in steps: the detector's copies in `M2`, the stretch round trip in `M3`, the per-exposure frame allocation in `M4`, the panel's bitmap in `M5` and the last full-resolution bitmap in `M6`.

## Removing the forced collection

`GC.Collect()` runs after every prepared frame (`NINA/ViewModel/ImageControlVM.cs:658`) and causes 244 blocking generation 2 pauses in the baseline, 42.5 ms each on average. The owner added it because memory was not reclaimed fast enough after each frame's buffers were released.

Decision D12 in [decision-log](../03-decisions/decision-log.md) removes the call in M3, after the detector's and the stretch's bitmap copies are gone. The gate has two parts:

- **Peak private bytes do not rise**: measured over 300 frames with the baseline method, against the M0 baseline
- **No induced blocking collections remain**: the trace shows 0 collections with reason `Induced` from pipeline code

If the first part fails, the remaining native allocation is traced and removed before another attempt. The call does not stay on any path. Frame pooling in `M4` then removes the last frame-sized allocation that the collector would have to reclaim per exposure.

## Induced background collections from WPF

WPF requests a background collection when it creates bitmap objects under memory pressure. The baseline shows 210 of them, 169 from `RenderTargetBitmap` in the thumbnail path. The target thumbnail path in [display-and-ui-thread](display-and-ui-thread.md) does not use `RenderTargetBitmap`, so these disappear with M5.

## Frames in memory at the same time

The number of live frames is the number of buffers with at least one lease. Five mechanisms bound it:

- **Capture overlap**: the next exposure downloads while the previous frame is analyzed, so 2 frames coexist
- **Save queue**: up to `SaveQueueSize` frames wait for the worker, 2 by default
- **Panel**: the frame on screen stays leased
- **`ImageSaved` queues**: each queued event holds a lease, up to the queue limit per subscriber (decision D18); subscribers queue the same frames, so the queues add at most one queue limit of distinct frames
- **Plugins**: a plugin holds a frame for as long as it keeps a lease; the warning above makes a growing number visible

For a 26 MP mono camera the derived bound for the host without queued events is 4 to 5 frame buffers, 208 MB to 260 MB, plus rendered buffers and scratch. A 61 MP camera scales that by 2.3. Neither figure is measured.

## History records

Per-frame history records are small and unbounded: 35 KB per frame in the baseline, including plugin records. They are not pixel memory and are a product decision outside this redesign.
