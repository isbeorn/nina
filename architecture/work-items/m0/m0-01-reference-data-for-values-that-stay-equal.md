---
title: "M0-01: Reference data for values that stay equal"
tags:
  - work-item
  - m0
area: work-items
status: active
contentType: Reference
---

# M0-01: Reference data for values that stay equal

Work item of milestone `M0` in [m0-work-items](m0-work-items.md), from the deliverables of [m0-safety-net-and-baselines](../../image-pipeline/05-milestones/m0-safety-net-and-baselines.md). Roadmap entry P10 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- Stored outputs per reference frame: statistics with histogram, stretch tables and hashes of stretched samples, contrast detection values, and SHA-256 hashes of saved FITS and XISF files
- The tests that compare current output with the stored values

## Complete when

1. The reference files are in the repository, and one test per group reads them
2. The tests pass on the 3.x code that produced the values
3. A reference value changed on purpose makes its test fail

## Does not count as complete

- Reference values produced by code that the version 4 line has already changed
- A tolerance where the plan asks for equal values: integer statistics, histogram, stretch and file hashes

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
