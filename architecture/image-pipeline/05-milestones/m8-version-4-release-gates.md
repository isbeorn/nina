---
title: "Milestone 8: version 4 release gates for the image pipeline"
tags:
  - milestones
  - m8
  - star-detection
  - migration
  - plugins
area: milestones
status: active
contentType: Reference
---

# Milestone 8: version 4 release gates for the image pipeline

Milestone 8 holds what the image pipeline adds to the gates of the version 4 stable release. NINA v2 is validated on real data, the detector settings of 3.x profiles migrate with a tested step and plugin authors get a guide to every removed member. It adds no pipeline feature and no plugin gate. Decisions D15, D23, D24, D27 and D29 in [decision-log](../03-decisions/decision-log.md) define it. Its work items, with the checks that complete each one, are tracked in [m8-work-items](../../work-items/m8/m8-work-items.md).

## Goal and entry criteria

After `M8`, the pipeline does not block the version 4 release. Three entry criteria apply:

1. [m6-event-fan-out-and-neutral-contracts](m6-event-fan-out-and-neutral-contracts.md) and [m7-accord-imaging-fork-removal](m7-accord-imaging-fork-removal.md) are complete
2. The owner's first set of labeled frames and focus sweeps exists
3. The user data migration of version 4 exists as a framework that a step can plug into, see [user-data-migration](../../headless-core/03-target-design/user-data-migration.md)

The data collection and the comparison tool can start as soon as [m2-star-detection-in-the-pixel-core](m2-star-detection-in-the-pixel-core.md) is in a nightly build.

## Deliverables

### Validation of NINA v2 on real data

Close the 5 gates in [star-detection-in-the-pixel-core](../04-target-design/star-detection-in-the-pixel-core.md):

| Gate | What closes it |
| --- | --- |
| HFR accuracy on color frames | Recorded focus sweeps from real one-shot-color cameras; the synthetic difference is not a gate by itself |
| Accuracy on real frames | Frames with independent labels or catalog matches |
| Focus sweeps against v1 | Recorded focus runs on mono and color cameras, with v1 results from 3.x |
| Memory and time against v1 | Measured on the pixel core implementation, against the stored v1 numbers from `M0` |
| A modest acquisition PC | One capture on that hardware class |

Three gates need data from real equipment. The owner records a first set, and nightly testers add coverage (decision D15). Three things make that data usable:

- **A recording procedure**: which frames to save, which settings to note and how to submit them
- **A source for v1 results**: NINA v1 does not run on version 4; a 3.x build analyzes the same files, with the 84 fingerprints as a check that it reproduces v1
- **A comparison tool**: runs v2 over a submitted sweep, reads the v1 results and reports best-focus position and HFR per frame for both

### Values that are compared across time

Check the 3 places that compare HFR values across frames with NINA v2 results: autofocus, the HFR history with its triggers and file name patterns. One recorded session per place is the evidence.

### Migration of detector settings in profiles

Add the pipeline's step to the copy-and-migrate flow of version 4 (decision D23). The step works on the copy and never on a 3.x file:

- **Selection**: a profile that uses the built-in NINA v1 selects NINA v2 (decision D14)
- **Settings**: each detection setting of the profile is mapped to its v2 parameter or dropped with a recorded reason
- **Notice**: each affected profile shows once that the detector changed and that HFR values differ
- **Plugin detectors**: a profile that names a plugin detector keeps its selection; the selector uses the default while that plugin is not installed (`NINA/Utility/PluggableBehaviorSelector.cs:114-123`)
- **Selection key**: the selection is stored under the contract's type name (`PluggableBehaviorSelector.cs:43`); the detector contract has a new name in version 4 (decision D27), so the step rewrites the key

### Plugin author guide

Publish the guide that the removal list and the generated API difference feed:

- **Per removed member**: the replacement, a before-and-after example and the milestone that removed it
- **Behavior changes**: ordered `ImageSaved` delivery with its queue limit, the prepare timing, the frame lifetime rule with leases and the values from NINA v2
- **Version 4 basics**: the plugin folder `v4\Plugins\4.0.0`, the rebuild against version 4 packages, the rule that a plugin ships its own third-party assemblies and the rule that contracts are planned to stay after version 4.0, with a small break in a minor version where a gap is found (decision D29), with a pointer to [what-changes-for-plugin-authors](../../headless-core/03-target-design/what-changes-for-plugin-authors.md)

### No plugin gate

Decision D29 sets no plugin gate for the release and no gate that asks for a ported plugin. The contracts are checked by the plugin fixtures of `M2`, `M4` and `M6`. Authors find gaps by building against the preview packages of the nightly channel; the guide tells them where to report one.

### Final scans and capture

Run the scans and the measurement that describe the released state:

- **Contracts**: no pipeline contract signature references a WPF, `System.Drawing` or Accord type
- **Accord**: no host assembly references `Accord.Imaging`
- **Capture**: the full procedure from [how-the-baseline-was-measured](../01-evidence/how-the-baseline-was-measured.md), recorded as the version 4 baseline next to the 3.x capture without plugins

## Exit gates

`M8` is complete when all 8 statements hold:

1. The validation record names the data source and the pass criterion, written before the run, for each of the 5 gates and marks each as closed
2. Migration tests pass on 3.x profile fixtures with NINA v1 selected, with a plugin detector selected and with no selection
3. The 3.x fixture files have the same hashes before and after a migration run
4. The notice appears once per affected profile and not again
5. The guide has an entry for every row of the removal list and for every removed or changed pipeline member in the generated API difference
6. Both metadata scans pass
7. The version 4 capture is recorded, and its frame period, UI-thread share, allocation per frame and induced collections are below the 3.x values
8. One recorded session per place shows NINA v2 results in autofocus, in the HFR history with its triggers and in file name patterns

## What changes for users

Two things reach a user who moves from 3.x to version 4:

- **HFR values**: HFR and star counts come from a different measurement. Values recorded with 3.x are not comparable with values from version 4
- **Plugins**: a plugin appears in version 4 when its author publishes a version 4 build; the 3.x plugins and data stay on disk for a return to 3.x

## Risks specific to this milestone

Three risks need attention:

- **Field data does not arrive**: version 4 has no second detector to fall back to, so the release waits for the validation gates, see [risks](../06-open-items/risks.md)
- **Autofocus behavior with v2**: the branch changes star tracking in `AutoFocusVM`; focus sweeps against v1 are the evidence that the change holds
- **A contract gap surfaces after the release**: no port is required before version 4.0, so a gap can stay unseen until then; after it, decision D29 allows an addition or a small break in a minor version, and no redesign. The fixtures and the preview packages are the containment
