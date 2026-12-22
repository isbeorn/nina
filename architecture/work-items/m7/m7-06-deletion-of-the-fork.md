---
title: "M7-06: Deletion of the fork"
tags:
  - work-item
  - m7
area: work-items
status: active
contentType: Reference
---

# M7-06: Deletion of the fork

Work item of milestone `M7` in [m7-work-items](m7-work-items.md), from the deliverables of [m7-accord-imaging-fork-removal](../../image-pipeline/05-milestones/m7-accord-imaging-fork-removal.md). Roadmap entry V25 in [v4-stage-2-foundation](../../roadmap/v4-stage-2-foundation.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The shared helpers `DetectionUtility`, `ImageUtility.Convert16BppTo8Bpp` and `FastGaussianBlur(Bitmap)`, and the PostBuild steps that copy `Accord.Imaging.dll`
- The `Accord.Imaging` project, the package `NINA.Accord.Imaging` with its references, the installer component, the license entries and the stray `using Accord` directives

## Complete when

1. The solution and the installer contain no `Accord.Imaging`
2. `NINA/3rd-party-licenses.txt` and `ThirdPartyLicensesView.xaml` list the Accord packages that remain and no other
3. A search of the solution for `using Accord.Imaging`, for each of the 3 shared helpers and for `Accord.Imaging.dll` in project files returns nothing

## Does not count as complete

- Source files of the fork copied into another project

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
