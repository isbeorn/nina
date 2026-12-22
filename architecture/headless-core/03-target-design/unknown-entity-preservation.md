---
title: How unknown sequence entities survive a save
tags:
  - target-design
  - sequencer
  - persistence
  - compatibility
area: target-design
status: active
contentType: Conceptual
---

# How unknown sequence entities survive a save

A sequence file can name an instruction, condition, trigger or container that the running application does not know. Decision HD11 in [headless-decision-log](../02-decisions/headless-decision-log.md) requires that a save keeps the content of such an entity. This note is the design for it. The placeholder keeps the stored JSON, and the writer gives every object in it a new reference number. The change goes to 3.x first (roadmap entry P24), because both versions share the files and version 4 starts without plugins.

## What is lost today

Four losses happen in the current code, and a save makes each one permanent:

- **Settings of the entity**: the 4 placeholder classes keep the type name only, for example `NINA.Sequencer/SequenceItem/UnknownSequenceItem.cs:39-41`. The next save writes the placeholder type in place of the original one, so installing the plugin later does not bring the entity back
- **Settings of an entity that failed to load**: an exception while a known type loads also ends in a placeholder (`NINA.Sequencer/Serialization/JsonCreationConverter.cs:254-273`)
- **The kind of the entity**: the `switch` on `objectType` at `JsonCreationConverter.cs:265` tests a `Type` object against `ISequenceTrigger` and `ISequenceCondition`. It never matches, so a trigger or condition that fails to load becomes an unknown instruction
- **Values of known entities**: a stored object is written once with `$id`, and later uses point to it with `$ref`. When the first use is inside an unknown entity, the object is never created and a known entity that points to it loses its value

A container that is unknown keeps its child entities today, because the placeholder derives from `SequentialContainer`. It loses its own settings.

## Why the stored text cannot be written back unchanged

Sequences are saved with `PreserveReferencesHandling.All` (`NINA.Sequencer/Serialization/SequenceJsonConverter.cs:45-49`). Each save numbers all objects of the file again, starting at 1.

A fragment written back as it was read has the numbers of the previous save. They collide with the new ones. A test program with the same serializer settings shows the result: the file has duplicate numbers and does not load. The same applies to `[JsonExtensionData]`, which writes the kept members as they are.

## The design

The placeholder holds the fragment and 2 lookups. Names are proposed:

- **Fragment**: a detached copy of the stored `JObject`, taken before any upgrader changes it
- **Outer references**: for every `$ref` that points outside the fragment, the object it meant when the file was read
- **Live members**: `Parent` for every placeholder, and `Items`, `Conditions` and `Triggers` for a container. They are left out of the fragment and written from the placeholder, so editing the children keeps working

Reading follows 4 rules:

1. The original `$type` stays in the fragment; the placeholder's own type name is never stored
2. The placeholder is registered under the fragment's `$id`, so a reference to the entity resolves
3. Every `$id` inside the fragment is registered as pending. When a known entity later refers to one, the object is created from the fragment at that moment
4. A `$ref` that resolves to nothing is an error in the log with the file and the number, not a silent `null`

Writing follows 3 rules:

1. Each `$id` in the fragment gets a new number from the serializer's own reference resolver, and inner `$ref` values are translated
2. An outer reference is written by the serializer from the object: as `$ref` when the object is in the file already, and in full when its first use was deleted
3. A clone shares the fragment and gets its own numbers when it is written

## Two paths that need care

The reader has 2 optimizations that affect the capture:

- **Streaming envelope**: for a known type the reader sees only the header and then streams the content. When loading fails halfway, the fragment is no longer available. The reader then loads that file again without streaming, once
- **Reused tokens**: `ownedReader` hands out the live token (`JsonCreationConverter.cs:130-140`), so the capture copies it before `Populate`

A type is created from a pending object only when it belongs to a NINA assembly or a loaded plugin. The fragment never causes an assembly load.

## What this does not solve

Three limits remain and belong in the release notes of 3.x:

- **Older 3.x builds**: a build without P24 still drops the content. The first version 4 nightly names the lowest 3.x version that is safe to use on shared files
- **New properties of known entities**: a property that version 4 adds to a built-in instruction is dropped when 3.x saves the file. A version 4 change that needs such a property states that in its pull request
- **Shared identity**: an object created from a pending entry and the copy inside the fragment are 2 objects after a save. Both keep their value

## How the design was checked

A prototype on 2026-12-21 used `Newtonsoft.Json` 13.0.3 with the same type name and reference settings and a small model of items and containers. It is not NINA's converter code. Seven results held:

- Every `$id` was unique after 3 load and save cycles without the plugin
- A known item kept a value first stored inside an unknown item
- Known children of an unknown container kept their values
- With the plugin back, its settings, its list and its parent were the original ones
- An object shared with a known entity outside the fragment was still shared
- A clone of the placeholder kept the settings
- Deleting the entity that first stored a shared object wrote the object in full in the next place

P24 turns these into tests on the real converters and the corpus.

## Tests that P24 needs

Six cases, each for instruction, condition, trigger and container where it applies:

1. Load without the plugin, save, load with the plugin: all stored values are equal
2. The same after 3 saves, after a clone and after a move to another container
3. A known entity refers to an object first stored in an unknown entity
4. An unknown entity refers to an object that was deleted
5. A known type that throws while it loads keeps its content and its kind
6. An unknown entity nested in an unknown container
