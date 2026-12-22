---
title: "Milestone 6: event fan-out and neutral contracts"
tags:
  - milestones
  - m6
  - events
  - plugins
area: milestones
status: active
contentType: Reference
---

# Milestone 6: event fan-out and neutral contracts

Milestone 6 changes how `ImageSaved` reaches its subscribers and completes the neutral contract set. Each subscriber receives frames in order from its own bounded queue. The event arguments give frame, analysis and preview, and the bitmap members and `IRenderedImage` are deleted. After this milestone no pipeline contract needs a WPF, GDI+ or Accord type and no full-resolution bitmap is created per frame. Its work items, with the checks that complete each one, are tracked in [m6-work-items](../../work-items/m6/m6-work-items.md).

## Goal and entry criteria

After `M6`, a slow `ImageSaved` handler delays only itself, and a plugin built for version 4 does its image work with pixel core types. Three entry criteria apply:

1. [m4-frame-pipeline-and-save-decoupling](m4-frame-pipeline-and-save-decoupling.md) is complete
2. [m5-display-proxy-and-ui-thread](m5-display-proxy-and-ui-thread.md) is complete, so the panel and the thumbnail strip no longer read a full-resolution bitmap
3. [m7-accord-imaging-fork-removal](m7-accord-imaging-fork-removal.md) (roadmap entry V25 in [00-Roadmap-Index](../../roadmap/00-Roadmap-Index.md)) is complete before `M6` deletes `IRenderedImage`, `RenderBitmapSource` and the `ImageUtility` bitmap methods, so no Accord caller still depends on them

The queue work needs only `M4` and can start before `M5` and `M7` complete.

## Deliverables

### Per-subscriber dispatch for ImageSaved

Replace the single `Task.Run` in `ImageSaveController` (`NINA/ViewModel/ImageSaveController.cs:111-126`) with the dispatch described in [events-and-plugin-fan-out](../04-target-design/events-and-plugin-fan-out.md):

- **One queue per delegate** in the invocation list, created on subscribe and drained on unsubscribe
- **One consumer per queue**, so a subscriber never runs for 2 frames at once
- **Bounded queues**: past the limit, the oldest queued event for that subscriber is dropped, logged with the subscriber's type name and shown as a notification (decision D18 in [decision-log](../03-decisions/decision-log.md))
- **One lease per queued event**: taken when the event is queued, released when the handler returned or the event was dropped (decision D25)
- **Limit value**: set here from measured handler times and frame sizes, with a warning at a lower length
- **Exception handling** per invocation, logged with the subscriber's type name
- **Async event contract**: `ImageSaved` and `ImagePrepared` use async delegate signatures (`Func<object, TEventArgs, Task>`) or an explicit async registration API so each subscriber's per-delivery scoped frame view stays valid until the returned task completes; this avoids `async void` handlers on fire-and-forget `EventHandler<T>` returning at the first `await` and losing frame access mid-method. Any synchronous `EventHandler<T>` subscriber that awaits or offloads work must call `Lease()` synchronously before yielding
- **Shutdown**: pending events are delivered or abandoned after a timeout when the application closes

### Neutral event payloads

Give the 4 event argument types the payload from [events-and-plugin-fan-out](../04-target-design/events-and-plugin-fan-out.md). `ImageSaveFailed` hands out its frame through a scoped view as well. Every signature uses pixel core and base class library types only:

- **Frame**: the image data object with samples, metadata and statistics, on every argument type
- **Analysis**: the detection result with provenance, wherever analysis is complete
- **Preview**: a core image buffer at preview proxy size, with a documented minimum width
- **Deleted**: `ImageSavedEventArgs.Image`, `ImagePreparedEventArgs.RenderedImage`, `BeforeFinalizeImageSavedEventArgs.Image` and `BeforeImageSavedEventArgs.ImagePrepareTask` (`Task<IRenderedImage>`)

The built-in thumbnail and history consumers read these members.

### Render operation, headless codecs and the end of IRenderedImage

Offer the stretched image at full resolution as an operation instead of an object that every frame creates, and migrate the last host bitmap callers before deleting the old surface:

- **Render operation**: frame, region, stretch parameters and debayer options in; a core image buffer out, owned by the caller
- **Last host bitmap callers migrated**: `BaseImageData.SaveTiff` (`NINA.Image/ImageData/BaseImageData.cs:465`, which calls `RenderBitmapSource()` and WPF `TiffBitmapEncoder`) and `BaseImageData.FromFile` TIFF, PNG, JPEG and GIF decoding (`BaseImageData.cs:573-589`) move to `Magick.NET-Q16` per revised decision HD31 (2026-12-21) in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md); `CacheSkySurveyImageFactory.Render` has moved in `M7`
- **Deleted**: `IRenderedImage` and `RenderedImage`; `IDebayeredImage`, `DebayeredImage` and `DebayeredImageData.ImageSource`; `IImageData.RenderBitmapSource` and `RenderImage`; `IExposureDataFactory.CreateImageArrayExposureDataFromBitmapSource` and `CreateRenderedImageFromBitmapSource`; the remaining `ImageUtility` members that take or return `Bitmap` or `BitmapSource`
- **No successor type**: `IRenderedImage` leaves without one (decision D26); stretch parameters and debayer options are arguments of the render operation

### Annotator contract

Replace `IStarAnnotator.GetAnnotatedImage`, which takes and returns a `BitmapSource`:

- **On-screen display**: star markers render as UI viewport overlays in frame coordinates ([m5-display-proxy-and-ui-thread](m5-display-proxy-and-ui-thread.md))
- **Off-screen pixel rasterization**: optional headless rasterization onto pixel buffers uses `Magick.NET-Q16` per revised decision HD31 in [headless-decision-log](../../headless-core/02-decisions/headless-decision-log.md), with a minimal test fixture exercising the contract

### Conversion helpers in the WPF layer

Complete the two-way extension methods in the WPF layer, see [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md): `CoreImageBuffer` to frozen `BitmapSource` for display, and `BitmapSource` to `CoreImageBuffer` for plugins that pass a finished bitmap into `IImagingMediator.SetImage`.

### Coverage check against the removal list

Walk the removal list from [m0-safety-net-and-baselines](m0-safety-net-and-baselines.md). Every member is deleted or has a recorded reason to stay, and each row names its replacement.

### Migration entries for plugin authors

Write one entry per removed member for the guide in [m8-version-4-release-gates](m8-version-4-release-gates.md): the replacement and a before-and-after example.

## Exit gates

`M6` is complete when all 8 statements hold:

1. A test with 2 subscribers, one slow, shows in-order delivery to each and no delay for the fast one
2. A test shows that every saved frame reaches every subscriber that stays under the queue limit, including under an exception in another subscriber
3. A test with a subscriber past the limit shows the dropped event in the log and as a notification
4. A 300-frame trace shows no full-resolution bitmap creation per frame
5. A metadata scan of the pipeline contracts finds no signature that references a WPF, `System.Drawing` or Accord type, outside the conversion helpers and the WPF view models and controls
6. Every member on the removal list is deleted or has a recorded reason to stay
7. A plugin fixture in the test project subscribes to all 4 events, reads frame, analysis and preview, renders a full-resolution buffer and converts it with the helper
8. A lease test passes: a queued event keeps its frame's buffer out of the pool, and a dropped or delivered event returns it

## What changes for plugins

Every plugin that subscribes to a frame event changes its handler. Four things are different:

- **Payload**: frame, analysis and preview instead of a full bitmap
- **Delivery**: `ImageSaved` arrives in frame order, one frame at a time per subscriber
- **Limit**: a subscriber that stays slower than the frame period falls behind and, past the queue limit, misses the oldest queued frame
- **Lifetime**: the frame and the preview are readable during the handler; a handler that keeps them takes a lease or copies

The baseline shows what the payload change is worth: one plugin spends 236 ms per frame encoding the full bitmap in 2 handlers, and a preview-sized buffer removes most of that work.

## Risks specific to this milestone

Four risks need attention:

- **Contracts designed without their users**: the 4 plugins in [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md) show the uses to cover; the fixtures model them, and the preview packages let authors report a gap before version 4.0. No port is required (decision D29), so a gap can also surface after the release, where it is closed by an addition or, if necessary, by a small, deliberate break in a minor version named in the release notes (decisions HD18 and D29)
- **A dropped event that a plugin depends on**: a plugin that counts frames or stacks them misses one when its queue overflows; the notification names the plugin, and the limit is chosen so that only a subscriber slower than the frame period over a sustained run reaches it
- **Subscriber identity**: a plugin that subscribes the same delegate twice gets 2 queues; match current multicast behavior in a test
- **Shutdown ordering**: plugins are torn down while events are pending; the consumer must not call into a disposed plugin
