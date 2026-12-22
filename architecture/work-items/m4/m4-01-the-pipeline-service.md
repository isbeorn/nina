---
title: "M4-01: The pipeline service"
tags:
  - work-item
  - m4
area: work-items
status: active
contentType: Reference
---

# M4-01: The pipeline service

Work item of milestone `M4` in [m4-work-items](m4-work-items.md), from the deliverables of [m4-frame-pipeline-and-save-decoupling](../../image-pipeline/05-milestones/m4-frame-pipeline-and-save-decoupling.md). Roadmap entry V26 in [v4-stage-3-middle-layers](../../roadmap/v4-stage-3-middle-layers.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The service with its 4 stages and its concurrency rules
- The static semaphore in `ImageControlVM` and the processing code in `ProcessAndUpdateImage` are removed

## Complete when

1. The event-order test passes: the analysis result is complete in `ImagePrepared`, `BeforeFinalizeImageSaved` and `ImageSaved`, and `ImagePrepared` is raised in frame order
2. A test with a slow presentation stage shows unchanged save completion times
3. A test shows that no frame queued for saving is dropped or reordered under coalescing
4. The frame period at 0.1s exposures is below the threshold set in `M0`

## Does not count as complete

- A service that forwards to the old processing code in `ImageControlVM`

## Record

- **Status**: Open
- **Pull request**: none
- **Verified on**: none
- **Shortcut scan**: none
- **Note**: none

Evidence per check:

1. none
2. none
3. none
4. none
