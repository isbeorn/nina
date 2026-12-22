---
title: How frame events reach built-in consumers and plugins
tags:
  - target-design
  - events
  - plugins
  - contracts
area: target-design
status: active
contentType: Reference
---

# How frame events reach built-in consumers and plugins

The 4 frame events keep their names and their position in the frame's life. Version 4 changes 2 things: `ImageSaved` is delivered in frame order from a bounded queue per subscriber, and every event payload is neutral: frame, analysis and a preview buffer. No event argument holds a bitmap or a rendered image. This note defines the contracts from decisions D2, D7, D18, D21 and D25 to D27 in [decision-log](../03-decisions/decision-log.md).

## Delivery in 3.x and its gaps

[plugin-facing-contracts](../02-current-state/plugin-facing-contracts.md) describes how each event is raised. Three gaps follow from that delivery:

- **No order across frames for `ImageSaved`**: each frame's handlers run on a new task (`NINA/ViewModel/ImageSaveController.cs:111`), so a slow handler for frame 1 can finish after frame 2's
- **No bound on concurrent handler work**: nothing limits how far a slow subscriber falls behind
- **Full resolution only**: handlers receive a 26 MP bitmap even when they need a thumbnail

## ImageSaved: one ordered queue per subscriber

Each `ImageSaved` subscriber gets its own first-in, first-out queue with one consumer. A subscriber sees frames in order and never runs for 2 frames at once. A slow subscriber delays only itself.

Rules for the queues:

- **No dropped events below the limit**: every saved frame reaches every subscriber that keeps up
- **No back-pressure on saving**: the save worker enqueues and continues
- **Lag is bounded**: past a set length, the oldest queued event for that subscriber is dropped, logged and shown as a notification (decision D18); M6 sets the length from measurements
- **A queued event holds a lease**: each entry keeps its frame's buffer out of the pool until the handler returned or the event was dropped (decision D25)
- **Exceptions stay contained**: a throwing handler is logged, and other subscribers are not affected

Order and the limit are part of the version 4 contract. A handler runs on a pool thread and never on the UI thread.

## ImagePrepared and the save-worker events

The other 3 events keep their timing:

- **`ImagePrepared`**: ordered per frame after analysis, one frame at a time; uses an async delegate (`Func<object, ImagePreparedEventArgs, Task>`) or an explicit async registration API so scoped frame views stay valid until each handler's returned task completes
- **`BeforeImageSaved`**: an async event that the save worker awaits before it waits for analysis; handlers can change metadata
- **`BeforeFinalizeImageSaved`**: an async event that the save worker awaits after analysis; handlers can add file name patterns

`ImageSaveFailed` is a fifth event and not one of the 4 frame events. It stays async and awaited, hands out the frame through a scoped view as the others do and has no bitmap member today.

In 3.x, `ImagePrepared` passes the image object from before the stretch (`NINA/ViewModel/ImageControlVM.cs:649`). The owner describes that as historical, not designed. The version 4 payload does not reproduce it.

## The payload of every event

Every event argument type uses pixel core and base class library types only. Three kinds of member make up the payload:

| Member | Type | Present on |
| --- | --- | --- |
| Frame | The image data object with its samples, metadata and statistics | All 4 event argument types |
| Analysis | The detection result with provenance | `ImagePrepared`, `BeforeFinalizeImageSaved`, `ImageSaved` |
| Preview | A pixel core image buffer: stretched, 8-bit, at preview proxy size | `ImagePrepared`, `ImageSaved` |

Four 3.x members have no counterpart and are removed: `ImageSavedEventArgs.Image`, `ImagePreparedEventArgs.RenderedImage`, `BeforeFinalizeImageSavedEventArgs.Image` and `BeforeImageSavedEventArgs.ImagePrepareTask` (`Task<IRenderedImage>`).

A consumer that needs the stretched image at full resolution calls the render operation on the frame and receives a core image buffer that it owns. A consumer that needs a `BitmapSource` converts a buffer with the WPF helper in [plugin-compatibility-rules](plugin-compatibility-rules.md).

The buffer type, its pixel layouts and its ownership rules are pixel core API and part of the review in [pixel-core](pixel-core.md). The preview's minimum size is listed in [open-questions](../06-open-items/open-questions.md).

## How long a handler may read the frame

Frame buffers are pooled, so the payload's samples have a stated lifetime (decision D25). Each delivery hands a subscriber its own scoped view wrapper:

- **Async subscription contract**: `ImageSaved` and `ImagePrepared` use async delegate signatures (`Func<object, TEventArgs, Task>`) or an async registration API so the dispatcher awaits the returned task before closing that delivery's scoped view; this prevents `async void` handlers on `EventHandler<T>` from returning at their first `await` and losing access mid-method
- **Synchronous `EventHandler<T>` rule**: wherever a synchronous `EventHandler<T>` signature remains, a handler that awaits or offloads work must call `Lease()` synchronously before yielding or returning
- **Longer lifetime**: a handler that needs samples after its task finishes takes a lease (`Lease(holder)`) and disposes it when done, or copies what it needs
- **After scope end**: a read or a `Lease()` call on an expired view fails with an exception; it never returns or revives another frame's samples

The preview buffer follows the same rule. Metadata, statistics and the analysis result are ordinary objects and can be kept. [memory-and-buffer-ownership](memory-and-buffer-ownership.md) defines the lease, the generation guard and the outcome of each mistake.

## Detector and annotator contracts

Two plugin contracts change with the payloads:

| Contract | In version 4 | Settled in |
| --- | --- | --- |
| Detector | One frame-based contract with required provenance and a new name, proposed as `IFrameStarDetector` (decision D27), see [star-detection-in-the-pixel-core](star-detection-in-the-pixel-core.md) | `M2` |
| Annotator | Viewport overlay in the UI (`M5`), plus optional off-screen pixel rasterization via `Magick.NET-Q16` (HD31) | `M5`, `M6` |

`IStarAnnotator.GetAnnotatedImage` takes and returns a `BitmapSource` in 3.x. In version 4 on-screen star markers render as viewport overlays in the UI, and headless or export pixel rasterization uses `Magick.NET-Q16` per revised decision HD31 (2026-12-21) in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md).

## Frame access for more than 16 bits

The frame abstraction in the pixel core represents `int` samples next to `ushort` samples. `IImageArray.FlatArrayInt` already exists at `NINA.Image/Interfaces/IImageArray.cs:19`, though no production camera path populates it yet; its leased replacement waits until the 32-bit experiment has a consumer and is listed in [open-questions](../06-open-items/open-questions.md).

## What a plugin author does

Every plugin is rebuilt for version 4 (decision D22), and a plugin that handles frame events changes its handlers in that port:

| Task | What the author does |
| --- | --- |
| Show or publish a small image | Read the preview buffer and convert or encode it |
| Process the stretched image at full resolution | Call the render operation and work on the core buffer |
| Read samples, metadata or statistics | Read the frame, as in 3.x |
| Keep a frame after the handler returns | Take a lease and release it when the work is done, or copy inside the handler |
| Keep up with fast sequences | Stay under the frame period per handler call, or pass the work to the plugin's own queue with a lease or a copy and return |

The baseline shows what the preview is worth: one plugin spends 236 ms per frame encoding the full bitmap in 2 handlers, and a preview-sized buffer removes most of that work.

## The x86 mediator

`ImageSaveMediatorX86` raises the save events in a different order and has an empty `ImageSaveFailed` implementation (`NINA.WPF.Base/Mediator/ImageSaveMediator.cs:71`). It existed for 32-bit releases and is dead code in a `win-x64` build. Decision D19 deletes it in 3.x prework (roadmap entry P01 in [v3-prework](../../roadmap/v3-prework.md)), so version 4 has one mediator.
