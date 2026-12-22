---
title: "Milestone 0: safety net and baselines"
tags:
  - milestones
  - m0
  - testing
  - baseline
area: milestones
status: active
contentType: Reference
---

# Milestone 0: safety net and baselines

Milestone 0 builds the reference numbers and lists that every later milestone is judged by. It stores the values that must not change, brings in the v1 comparison data and benchmarks from the v2 branch, lists every contract member that version 4 removes and closes the measurement gaps of the first capture. The x86 save mediator deletion runs as 3.x dead-code prework in roadmap entry P01 ([v3-prework](../../roadmap/v3-prework.md)). Its work items, with the checks that complete each one, are tracked in [m0-work-items](../../work-items/m0/m0-work-items.md).

## Goal and entry criteria

After `M0`, every performance claim has a recorded baseline, every value that must stay equal has a stored reference and the members that version 4 removes are listed with their replacement direction. `M0` has no entry criteria beyond the decisions in [decision-log](../03-decisions/decision-log.md).

The measurements run against the 3.x code and can start on a feature branch. The tests, tools and lists of P06, P10 and P11 merge on 3.x as prework, because they change no contract ([v3-prework](../../roadmap/v3-prework.md)).

## Deliverables

### Reference data for values that stay equal

Store the outputs that later milestones must reproduce:

- **Statistics**: every `IImageStatistics` value and the histogram for each reference frame
- **Stretch**: exact stretch tables and stretched-sample hashes for mono reference frames (integer table lookup on identical inputs), plus reference stretched outputs and documented pixel and statistical tolerances for color frames after non-Accord debayering
- **Contrast detection**: the returned values for each method on the reference frames
- **Saved files**: SHA-256 hashes of FITS and XISF files written by the current writers

### Comparison data and benchmarks from the v2 branch

Bring in the test assets of `experiments/star-detection-v2`, see [prior-star-detection-work](../01-evidence/prior-star-detection-work.md):

- **Fingerprints**: `NINA.Benchmark/StarDetectionV1Baseline.json` with its 84 NINA v1 results
- **Workloads**: the BenchmarkDotNet workloads and the per-frame runner
- **Corpus manifests**: file hashes for the external reference frames, which are not stored in the repository

The fingerprints are comparison data. NINA v1 does not run on version 4 (decision D24), so they record what v1 returned for each frame and setting, and `M8` uses them when v2 is validated against v1.

The branch does not merge as a whole (decision D16). Its detector code is source material for `M2`.

### Removal of the x86 save mediator (tracked in 3.x prework P01)

Delete `ImageSaveMediatorX86` and its registration (`NINA.WPF.Base/Mediator/ImageSaveMediator.cs:71`, `NINA/Utility/IoCBindings.cs:305-309`). NINA builds for `win-x64` only, so the class is dead code (decision D19). Its test in `NINA.Test/Mediator/ImageSaveMediatorTest.cs` goes with it. This dead-code cleanup lands on 3.x in roadmap entry P01 ([v3-prework](../../roadmap/v3-prework.md)) as prework under D20, rather than waiting for the version 4 branch split.

### Removal list

Produce the complete list of pipeline contract members that version 4 removes, with a metadata scan over the plugin-facing packages:

- **Rule**: every public member whose signature needs a WPF, `System.Drawing` or Accord type or that exists only for such a member, and the frame array members that leave under decision D25. A member that a milestone names is listed even when it is on a view model
- **Exclusion**: view models and controls that exist to drive WPF views, except `IImageControlVM.Image` (decision D17)
- **Output**: a checked-in list with one row per member, its replacement, the milestone that removes it and the plugins on the development PC that reference it
- **Starting point**: the first list in [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md)

The list is the source of the plugin author guide in [m8-version-4-release-gates](m8-version-4-release-gates.md).

### Public API difference against 3.x

Add a tool that generates the difference between the public API of the last 3.x packages and the current version 4 build:

- **Scope**: `NINA.Core`, `NINA.Image`, `NINA.Equipment`, `NINA.WPF.Base`, `NINA.Sequencer`
- **Purpose**: a complete record of removed, changed and added members for plugin authors; it is not a compatibility gate
- **Proof**: remove one public member in a scratch branch and confirm that the difference lists it

The pixel core gets its own API baseline in `M1`. Whether one tool serves both purposes is settled here.

### Pipeline capture as a repeatable procedure

Turn the one-time capture into a procedure with a fixed configuration. The script and analyzer are in `01-evidence/tools`; `M0` decides their permanent location in the repository. `01-evidence/tools/capture.ps1` formats numeric CSV columns with `[System.Globalization.CultureInfo]::InvariantCulture` so decimal commas on non-English Windows locales never corrupt `process.csv` columns.

Run it for each configuration that the first capture missed, see [how-the-baseline-was-measured](../01-evidence/how-the-baseline-was-measured.md):

| Capture | Closes which gap |
| --- | --- |
| No plugins loaded | NINA's own share of UI time, handler time and heap growth |
| Simulator in random or directory mode | Per-frame buffer allocation and the statistics pass |
| Color frame with debayering | The 48-bit path and unlinked stretch |
| ASCOM simulator camera | The transpose and narrowing conversion |
| Live view | Display-only frame rate |
| One autofocus run | The detector call path outside prepare |
| XISF, TIFF and compressed FITS | The other writers |
| Third heap snapshot after 1,000 frames | Bounded history against slow growth |
| A modest acquisition PC | Numbers for the hardware class that users run |
| NINA v2 selected, built from the branch | A first reference for frame-based detection; repeated in `M2` on the pixel core |

The capture without plugins is the baseline that version 4 is compared with, because version 4 starts without plugins (decision D22).

### Gate thresholds

Record the numeric thresholds that later milestones cite as "set in M0":

- **Frame period** at 0.1s exposures for `M4`
- **UI-thread busy share** for `M5`
- **Peak private bytes** over 300 frames for `M3`
- **Per-workload detection time and allocation** for `M2`

## Exit gates

`M0` is complete when all 6 statements hold:

1. The reference data for statistics, stretch, contrast detection and saved files is stored
2. The 84 fingerprints, the workloads and the corpus manifests are in the repository
3. The removal list is checked in
4. The API difference tool lists a removed member in a scratch branch
5. Baseline tables exist in this vault for every capture in the table above, or the capture is recorded as not possible with a reason
6. The thresholds above are written into the milestone notes that use them

## Risks specific to this milestone

Two risks need attention:

- **A baseline tuned to one machine**: every number so far comes from one capture, see [risks](../06-open-items/risks.md); the modest acquisition PC and the capture without plugins widen it
- **A removal list that misses a member**: the metadata scan covers signatures only; a member that returns `object` and hands out a bitmap at run time is found by review, not by the scan

## What this milestone does not do

`M0` adds no pixel core code and changes no pipeline behavior. It does not check plugin compatibility, because version 4 does not promise it.
