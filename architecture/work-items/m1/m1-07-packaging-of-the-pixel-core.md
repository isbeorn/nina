---
title: "M1-07: Packaging of the pixel core"
tags:
  - work-item
  - m1
area: work-items
status: active
contentType: Reference
---

# M1-07: Packaging of the pixel core

Work item of milestone `M1` in [m1-work-items](m1-work-items.md), from the deliverables of [m1-pixel-core-assembly-and-primitives](../../image-pipeline/05-milestones/m1-pixel-core-assembly-and-primitives.md). Roadmap entry V09 in [v4-stage-1-opening-the-line](../../roadmap/v4-stage-1-opening-the-line.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The assembly in the solution, in `NINA.Setup/Product.wxs`, as a NuGet package of its own and in the signing step
- The API baseline of the pixel core

## Complete when

1. The installer build contains the DLL, and the installed application starts
2. The build produces the NuGet package
3. A public member removed on purpose fails the baseline check

## Does not count as complete

- A baseline file changed in the same pull request without a line that says what changed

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
