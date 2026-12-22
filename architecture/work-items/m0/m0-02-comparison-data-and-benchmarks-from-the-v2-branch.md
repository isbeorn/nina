---
title: "M0-02: Comparison data and benchmarks from the v2 branch"
tags:
  - work-item
  - m0
area: work-items
status: active
contentType: Reference
---

# M0-02: Comparison data and benchmarks from the v2 branch

Work item of milestone `M0` in [m0-work-items](m0-work-items.md), from the deliverables of [m0-safety-net-and-baselines](../../image-pipeline/05-milestones/m0-safety-net-and-baselines.md). Roadmap entry P11 in [v3-prework](../../roadmap/v3-prework.md) delivers it. [work-item-conventions](../work-item-conventions.md) has the rules that apply to every item.

## Scope

- The 84 fingerprints of NINA v1, the BenchmarkDotNet workloads with the per-frame runner, and the corpus manifests with file hashes

## Complete when

1. `NINA.Benchmark/StarDetectionV1Baseline.json` holds 84 results
2. Each workload runs and reports time and allocated bytes
3. The manifests name a hash for every external reference frame

## Does not count as complete

- A merge of the whole branch (decision D16)
- Fingerprints generated again on detector code that has changed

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
