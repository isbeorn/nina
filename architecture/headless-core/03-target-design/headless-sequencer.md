---
title: How the sequencer runs without WPF
tags:
  - target-design
  - sequencer
  - contracts
area: target-design
status: active
contentType: Conceptual
---

# How the sequencer runs without WPF

The sequence engine, its entities and its serialization become a headless assembly. Views, data templates, drag-and-drop behaviors and the editing journal move into `NINA.Sequencer.WPF`. Three contract changes make the split possible: icons become neutral path data, list views become plain collections and the factory no longer needs a WPF application. The stored file format does not change, because sequence files stay compatible with 3.x (decision HD11 in [headless-decision-log](../02-decisions/headless-decision-log.md)).

## What divides where

The 107 files with WPF use fall into the groups from [sequencer-inventory](../01-current-state/sequencer-inventory.md):

| Group | Files | Target |
| --- | ---: | --- |
| Views, templates, behaviors, converters | 65 and 40 XAML files | `NINA.Sequencer.WPF` |
| Entities and engine with a real WPF dependency | 19 | Stay; the dependency is replaced |
| Entities that only use `ICommand` | 11 | Stay unchanged |
| Files with unused imports | 12 | Stay; the import is removed |

## Icons

`ISequenceEntity.Icon` is a WPF `GeometryGroup`, filled from a resource key in MEF metadata (`NINA.Sequencer/Utility/SequenceEntityExtensions.cs:24-48`). By decision HD15 the entity exposes neutral path data:

- **Contract**: a property of the icon type from [neutral-value-types](neutral-value-types.md)
- **Source**: the existing `ExportMetadata("Icon", ...)` key, 105 uses in the sequencer, looked up in a headless icon catalog
- **Catalog**: built-in icons are data in a headless assembly; a plugin adds its icons as data when it loads
- **Drawing**: a converter in `NINA.Sequencer.WPF` builds a geometry from the data at binding time

The engine then never touches a resource dictionary, and an entity can be created on any thread.

## Templates

Nineteen classes export a `ResourceDictionary` with the data templates for entities. They move to `NINA.Sequencer.WPF` unchanged in content. The headless assembly contains no XAML.

An entity and its template are linked by type through `DataTemplate DataType`, which keeps working across assemblies.

## List views and filtering

`ISequencerFactory` and 4 controllers expose `ICollectionView` for the sidebar lists. In version 4 the factory exposes the entity lists as collections, and the filter text and grouping become view-model properties. The view creates its collection view.

## The editing journal

Undo and redo for the sequence editor is implemented through WPF bindings and behaviors. It serves the editor only, so it moves to `NINA.Sequencer.WPF`. A headless run never edits a sequence interactively.

## Prompts and notifications during a run

Entities show notifications and, in a few cases, ask a question. Both go through the seams in [ui-seams](ui-seams.md). Each prompt states its unattended answer, so a sequence in a headless host continues or fails by rule, not by waiting.

## Stored sequences

Sequence files name types with namespace and assembly, and both versions read and write the same files. The design therefore keeps what the files contain:

- **Assembly name**: `NINA.Sequencer` stays the assembly of built-in entities
- **Type names and namespaces**: an entity that moves between folders keeps its namespace
- **Stored properties**: names and meaning stay; a new property has a default that reproduces the old behavior
- **Unknown entities**: `UnknownSequenceItem`, `UnknownSequenceCondition`, `UnknownSequenceContainer` and `UnknownSequenceTrigger` keep the stored content on save in both 3.x and version 4, because today they store only `base.Name = token` and overwrite unknown entities on save (decision HD11); the content gets new reference numbers, see [unknown-entity-preservation](unknown-entity-preservation.md)

The icon change does not touch the files, because the icon is not stored. [user-data-migration](user-data-migration.md) describes the rule and its round-trip test.

## Factory and cloning

`SequencerFactory` builds its lists from the composed entities and resolves icons while doing so. With a headless icon catalog it needs no application object and runs anywhere. Cloning, parent attachment and validation are engine behavior and do not change, in line with the rules in `NINA.Sequencer/ARCHITECTURE.md`.

## Expression entities

The generator in `NINA.Sequencer.Generators` already targets `netstandard2.0` and emits no WPF code. One member of the expression model exposes a brush (`NINA.Sequencer/Logic/Expression.cs:306`); it becomes a state value that the view maps to a color.
