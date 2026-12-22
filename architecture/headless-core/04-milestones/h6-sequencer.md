---
title: "H6: NINA.Sequencer becomes platform-neutral"
tags:
  - milestones
  - h6
  - sequencer
area: milestones
status: active
contentType: How-to
---

# H6: NINA.Sequencer becomes platform-neutral

H6 separates the sequence engine from its editor. Engine, entities and serialization stay in `NINA.Sequencer` on `net10.0`. Views, templates, behaviors and the editing journal move to `NINA.Sequencer.WPF`. After H6 a stored sequence loads and runs on Linux. Its work items, with the checks that complete each one, are tracked in [h6-work-items](../../work-items/h6/h6-work-items.md).

## Goal

A sequence can be loaded, validated, cloned and executed without a WPF application, and the sequence editor works as before.

## Entry criteria

Two criteria:

- **H5 is done**
- **The icon data type and catalog exist** from H2 (decision HD15)

## Deliverables

Eight deliverables, designed in [headless-sequencer](../03-target-design/headless-sequencer.md) and [replaceable-clock](../03-target-design/replaceable-clock.md):

- **`NINA.Sequencer.WPF`**: 65 code files and 40 XAML files, including the 19 template dictionaries
- **Icons as path data**: the entity contract exposes icon data from the catalog; a converter in the Windows layer builds the geometry
- **Factory without resources**: `SequencerFactory` builds its lists without an application object
- **Collections instead of collection views**: on the factory and 4 controllers
- **Prompts and file dialogs**: every entity that asks a question uses the prompt seam with an unattended answer, and `ExternalScript`, `LoadImagingLayout` and `SaveSequence` use the H2 file-dialog seam
- **Clock**: the engine and the entities take time and waits from the clock, and `ICustomDateTime` is removed
- **File compatibility with 3.x**: no change to stored names, the preservation of unknown entities that P24 adds to 3.x ([unknown-entity-preservation](../03-target-design/unknown-entity-preservation.md)), and the round-trip test from [user-data-migration](../03-target-design/user-data-migration.md) in CI (decision HD11)
- **Headless test access and simulated sequence**: `InternalsVisibleTo` granted for `NINA.Test.Headless`, and a stored sequence runs to its end on Linux

## Exit gates

H6 is done when 6 things hold:

- **Target**: `NINA.Sequencer` targets `net10.0`; the dependency report shows 0 for it
- **Corpus**: every sequence, template and target in the migration corpus loads; entities of missing plugins load as unknown entities
- **Round trip**: a sequence saved by version 4 loads again with equal content, and loads in a 3.x build with the same entity tree
- **Engine rules hold**: clone, reset, parent attachment and validation tests pass in the headless suite
- **Editor**: drag and drop, undo and redo, templates and the target list work, checked with the existing tests and by hand
- **Sequencer tests**: the 179 test files are divided, and the headless part passes on Linux

## Risks

- **Template lookup**: a template in another assembly is found by type; a missed resource merge shows as an empty editor item at run time, not at build time
- **Compatibility with 3.x**: a renamed property or type still loads in version 4 and fails in 3.x; the round-trip test is the guard, see HR13 in [headless-risks](../05-open-items/headless-risks.md)
- **Example sequences**: the examples that ship with the application stay shared in the same format per decision HD11 (not migrated) and must pass the 3.x and version 4 round-trip check
