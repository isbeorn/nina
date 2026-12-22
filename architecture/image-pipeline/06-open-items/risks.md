---
title: Risks of the image pipeline redesign and how each is contained
tags:
  - open-items
  - risks
area: open-items
status: active
contentType: Reference
---

# Risks of the image pipeline redesign and how each is contained

Twelve risks can make the redesign fail or cost more than planned. Three concern correctness, five concern plugins and four concern the project itself. The version 4 direction shapes them: every plugin has to be ported, the nightly channel starts without plugins, no gate waits for a port, frame buffers are pooled and the line runs for a long time before it ships. Each risk has a containment and a signal that shows it materializing.

## Correctness risks

These risks change numbers that users rely on.

### R1: the built-in detector reports different values

NINA v2 measures on linear data and reports different HFR values and star counts than v1. In version 4, autofocus, HFR triggers and history charts work with the new values, and no setting brings the old ones back.

- **Containment**: the validation gates in `M8`, including focus sweeps against v1 results from 3.x; provenance on every analysis result; a one-time notice for each migrated profile
- **Signal**: a focus sweep where v2 and v1 disagree on the best-focus position beyond the measured repeatability
- **Residual**: values recorded with 3.x and with version 4 are not comparable

### R2: version 4 has no fallback detector

NINA v1 is deleted in `M2` (decision D24). If v2 fails on a class of data that v1 handled, a version 4 user has no built-in alternative. A nightly tester meets this first.

- **Containment**: v2 validation on real data is a release gate; data collection starts when `M2` is in a nightly build; the 3.x data stays untouched, so a user can return to 3.x (decision D23)
- **Signal**: a tester report of frames where v2 finds no stars or unstable HFR and 3.x works
- **Residual**: a tester who needs such data before the gate closes goes back to 3.x for it

### R3: saved files differ

A writer change that alters one byte breaks downstream tools and trust in the data.

- **Containment**: SHA-256 equality on the reference set in `M4`, including boundary sizes
- **Signal**: any hash mismatch
- **Residual**: compressed FITS, XISF and TIFF have no baseline until `M0` adds one

## Plugin risks

These risks concern code that NINA does not control.

### R4: every plugin has to be ported

Version 4 loads no 3.x plugin (decision D22). A plugin without an active author is lost to version 4 users, and a user who depends on it stays on 3.x.

- **Containment**: the removal list and the plugin author guide name every removed member with its replacement; preview packages on the nightly channel from the milestone that builds each contract; 3.x keeps working with its plugins
- **Signal**: widely installed plugins without a version 4 build when the release gates close
- **Residual**: version 4.0 does not wait for any plugin (decision D29); a user whose plugin is missing stays on 3.x until it is ported

### R5: the nightly channel runs without plugins for a period

Nightly testers are the source of validation data (decision D15). A tester whose setup needs a plugin cannot run the version 4 nightly at the telescope until that plugin is ported.

- **Containment**: the owner's own data set does not depend on testers; preview packages exist as soon as the contracts a plugin needs exist; the comparison tool accepts frames recorded with 3.x
- **Signal**: few sweeps submitted from version 4 nightlies after `M2`
- **Residual**: tester coverage arrives later than in a compatible release

### R6: the new contracts miss a real use

A neutral contract designed without its users lacks something a plugin does today. Before version 4.0 that is a change request; after it, a change costs every affected plugin a new build. No gate asks for a ported plugin (decision D29), so nothing forces a gap to show before the release.

- **Containment**: one recorded replacement per member on the removal list; plugin fixtures in the test project that model the uses of the 4 plugins in [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md); preview packages that authors can build against during the whole nightly period
- **Signal**: an author reports a use that no replacement covers
- **Residual**: this containment is weaker than a required port. A gap found after version 4.0 is closed in a minor version, by an addition or by a small break (decision D29)

### R7: a behavior change surprises a ported plugin

A port that compiles can still behave differently: `ImageSaved` arrives in order from a bounded queue, and prepare completes before the panel update. The frame lifetime rule is the third change and has its own entry, R12.

- **Containment**: each change is listed in [plugin-compatibility-rules](../04-target-design/plugin-compatibility-rules.md) and in the author guide; a dropped event is logged and shown as a notification with the plugin's name
- **Signal**: drop notifications for a plugin during normal sequences; a plugin that shows a stale image after awaiting prepare
- **Residual**: a plugin that counts or stacks frames misses one when its queue overflows

### R12: a plugin mishandles frame lifetime

Frame buffers are pooled from version 4.0 (decision D25). A plugin that keeps a frame without a lease, never releases a lease or holds leases for a long time is a new kind of defect that 3.x could not have.

- **Containment**: a read after the handler ended fails with an exception instead of returning another frame's samples; a leaked lease costs a fresh allocation and never wrong data; a holder with more leases than a set number is named in a warning; copying inside the handler is always allowed, see [memory-and-buffer-ownership](../04-target-design/memory-and-buffer-ownership.md)
- **Signal**: exceptions from a plugin's deferred work in the log; lease warnings for a plugin; private bytes that grow with the number of frames
- **Residual**: code that takes a raw pointer to the samples and uses it after its scope is not caught outside test builds; such a read returns wrong samples without an error

## Project risks

These risks concern effort and schedule.

### R8: the migration maps detector settings wrongly

Version 4 copies 3.x user data and migrates the copy (decision D23). The pipeline's step moves profiles from NINA v1 to v2 and maps their detection settings. A wrong mapping changes autofocus behavior without an error.

- **Containment**: migration tests on 3.x profile fixtures in `M8`; a recorded mapping for every setting; the one-time notice; 3.x files are never modified, so the migration can be repeated
- **Signal**: a migrated profile whose autofocus runs differ from a fresh version 4 profile with the same intent
- **Residual**: settings without a v2 counterpart are dropped with a recorded reason

### R9: the validation data arrives late or unusable

Three gates need frames from real equipment: labeled or catalog-matched frames and focus sweeps, including one-shot-color cameras. The gates are part of the version 4 release, and no second detector exists to release with instead.

- **Containment**: data collection starts at `M2`, not at `M8`; a recording procedure and a comparison tool make tester data usable; the owner supplies a first set (decision D15)
- **Signal**: `M5` to `M7` complete while the gates have no data
- **Residual**: the version 4 release waits for these gates

### R10: the public pixel core API is wrong at version 4.0

Decision D10 makes the API stable from the first stable release that contains it. The package has NINA's version (decision D28), so a mistake found later is corrected in a minor version at the cost of a break for everything that uses the changed member. The pool and lease types add the part of the API that is hardest to change afterwards.

- **Containment**: the API review in `M1`; the whole version 4 nightly period as the time in which the API can change; `M2` to `M7` as consumers within that period
- **Signal**: host code that needs to work around the API
- **Residual**: the `int` sample path has no consumer before version 4.0 and is the part most likely to need an addition

### R11: the long-running line grows and drifts

Version 4 collects every breaking change of the project, not only this redesign. The pipeline work can be complete for a long time before it reaches a user. 3.x receives fixes and small features meanwhile (decision D29), and each one has to be carried into a codebase that moves away from it.

- **Containment**: [roadmap](../05-milestones/roadmap.md) lists adjacent work as outside the milestones; each milestone has a section on what it leaves out; nightly builds put each milestone in front of testers; [version-4-strategy](../../version-4-strategy.md) owns the release criteria of the line
- **Signal**: a milestone pull request that changes files outside its deliverables; measured gains that are more than one 3.x release old without a version 4 release date
- **Residual**: the release date of version 4 is not set by this vault

## A risk in the evidence itself

Every pipeline number in this vault comes from one capture on one machine with a cached simulator frame, NINA v1 selected and 30 plugins loaded, see [how-the-baseline-was-measured](../01-evidence/how-the-baseline-was-measured.md). Milestone gates that cite those numbers would be tuned to that setup, and version 4 starts without plugins.

`M0` contains this by re-measuring in the configurations listed in [open-questions](open-questions.md) before any threshold is fixed. Until then, treat the shares in [where-frame-time-goes](../01-evidence/where-frame-time-goes.md) as a ranking of causes, not as predictions for another system.
