---
title: How user data moves from 3.x to version 4
tags:
  - target-design
  - migration
  - persistence
area: target-design
status: active
contentType: Conceptual
---

# How user data moves from 3.x to version 4

Version 4 keeps its data in `v4` under the NINA application data folder. On first start it copies what a 3.x installation stored there and migrates the copy; it never writes to a 3.x file (decisions HD8 and HD10 in [headless-decision-log](../02-decisions/headless-decision-log.md)). Sequences, templates and targets are the exception: both versions share them in place and in one format (decision HD11). Migration works on the stored text and database content, not through 3.x classes. This note lists what is migrated, what stays shared, how a step is built and how the result is tested.

## What counts as user data

Each kind of data has one of 3 treatments:

| Data | 3.x location | Format | Version 4 treatment |
| --- | --- | --- | --- |
| Profiles | `Profiles` under the application data folder | Data contract XML, which stays (decision HD34) | Copy and migrate |
| Dock layouts | Beside each profile, `.dock.config` | XML of the docking library | Copy; reset if it cannot be read |
| Application settings | `user.config` in a folder named after the executable path | .NET configuration XML | Import into the settings store |
| Plugin settings, application-scoped | Sections in the same `user.config` | .NET configuration XML | Keep for the plugin to import |
| Plugin settings, profile-scoped | Inside the profile | XML | Migrate with the profile |
| Database | `NINA.sqlite` in the application data folder | SQLite | Copy and migrate with scripts |
| Sequences, templates, targets | User folders named in the profile | JSON with type names | Shared in place, see "Shared sequence files" |

Three kinds of content are not migrated:

- **Caches**: sky survey tiles, framing cache and similar; rebuilt on demand
- **Logs and crash dumps**: belong to the version that wrote them
- **Plugin-owned folders and plugin binaries**: a plugin migrates its own files; binaries are reinstalled (decision HD7)

Saved images are user output and are never touched.

## Where version 4 keeps its data

Version 4 uses the versioned subfolder `v4` inside the application data folder:

```text
<application data>/NINA/            3.x data, read-only for version 4
<application data>/NINA/v4/Profiles
<application data>/NINA/v4/Settings
<application data>/NINA/v4/Database
<application data>/NINA/v4/Plugins/4.0.0
<application data>/NINA/v4/PluginStaging
<application data>/NINA/v4/PluginDeletion
<application data>/NINA/v4/migration.json
```

Plugin-owned folders and caches of version 4 are below `v4` as well. A 3.x start deletes its own `PluginStaging` and `PluginDeletion` folders completely (`NINA.Plugin/PluginLoader.cs:198` and `:223`); with the version 4 folders below `v4`, that cannot remove a pending version 4 plugin update.

On Linux the application data folder resolves to the user's data directory through the same `Environment.SpecialFolder` value. One path service returns these folders, see [platform-services-and-native-libraries](platform-services-and-native-libraries.md).

## How migration runs

Migration is a library function in a headless package, so a test and a host can both run it. It proceeds in 5 steps:

1. Find the 3.x data and decide whether a migration is needed, from `migration.json`
2. Copy the source files into a staging folder under the version 4 root
3. Run every migration step on the staged copy
4. Validate the result by loading it with version 4 code
5. Move the staged data into place and record what was migrated, from which files and when

If a step fails, the staged copy is discarded, the 3.x data is unchanged and version 4 reports which file failed. The user can then start with defaults or retry.

## How a migration step is built

A step transforms stored content from one format version to the next:

- **Input is the stored form**: an XML document or a database; never a 3.x class
- **One step per format change**: steps are ordered and each has a number
- **Every migrated file states its format version**, so later version 4 releases use the same mechanism for their own changes
- **Unknown content is kept**: elements a step does not know stay in the file where the format allows it; `H2` makes `Profile` (`NINA.Profile/Profile.cs:59`) implement `IExtensibleDataObject`, which 3.x does not, so that `DataContractSerializer` preserves unknown XML elements outside `PluginSettings`

The 3.x profile loader has one such transform already, as a string replacement (`NINA.Profile/ProfileService.cs:420-428`). Version 4 makes it a general mechanism.

## Steps this plan needs

Five steps follow from the headless work:

- **Colors**: the WPF color elements in profiles become the neutral color value, read from the `A`, `R`, `G` and `B` values, see [persisted-and-public-wpf-types](../01-current-state/persisted-and-public-wpf-types.md)
- **Renamed or moved types**: XML namespaces in profiles are rewritten where a type moved
- **Application settings**: the 15 host values, including `WindowPlacement` XML and WPF font settings, are read from the newest `user.config` and written to the settings store as neutral or string-serialized values, see [settings-store](settings-store.md)
- **Paths**: stored folder paths that point into the 3.x data folder are redirected to the `v4` folder; paths to sequence, template, target and image folders stay as they are
- **Detector choice**: profiles that selected the NINA v1 detector select NINA v2, as the image pipeline plan defines

Further steps come from the cleanup work in [cleanup-candidates](cleanup-candidates.md).

## Finding the 3.x application settings

The 3.x settings file is not in one fixed place. Its folder name contains a hash of the executable path, with one subfolder per application version. One development PC has 18 such folders for the executable name, with up to 13 version folders each.

The import therefore selects by rule: the `user.config` with the highest application version, and the most recent write time among equals. The import logs which file it used.

The same file holds the application-scoped settings of plugins as separate sections; the file inspected has 21 sections. Version 4 copies the selected file into its `Settings` folder as `legacy-user.config`, so that a rebuilt plugin can import its section, see [what-changes-for-plugin-authors](what-changes-for-plugin-authors.md).

## Shared sequence files

Sequences, templates and targets live in folders the user chose, by default under the documents folder. Both versions read and write them there, in one format. Compatibility holds in both directions as a best effort:

- **3.x file in version 4**: opens directly, without conversion
- **Version 4 file in 3.x**: opens; an instruction that exists only in version 4 shows as an unknown entity
- **Plugin instructions**: resolve where the plugin is installed for that version, and show as unknown entities elsewhere; the sequencer has 4 placeholder types for this
- **No copy**: the migrated profile keeps pointing at the same folders

The rule constrains version 4 code in 4 ways:

- **Names stay**: built-in entities keep type name, namespace and the assembly name `NINA.Sequencer`
- **Properties stay readable**: a stored property keeps its name and meaning; a new property has a default that reproduces the old behavior
- **Unknown content survives a save**: `UnknownSequenceItem`, `UnknownSequenceCondition`, `UnknownSequenceContainer` and `UnknownSequenceTrigger` keep the stored content on save in both 3.x and version 4, replacing today's `base.Name = token` behavior (decision HD11); [unknown-entity-preservation](unknown-entity-preservation.md) has the design
- **Plugins keep their names**: a plugin that renames its assembly or entity types supplies an upgrader and loses the direction back to 3.x

"Best effort" has a defined edge: a file that uses version 4 instructions runs fully in version 4 only. 3.x opens it and shows what it does not know.

## Importing again

A user who went back to 3.x for a while can import profiles, settings and the database again later. The import is per kind of data and per profile, and it never overwrites version 4 data without asking: an imported profile arrives as a new profile.

## How migration and compatibility are tested

Both are tested against real stored data, not against hand-written samples only:

- **Corpus**: 3.x profiles, dock layouts, settings files, databases, sequences, templates and targets, from the owner and from volunteers, with personal values removed
- **Coverage of history**: files written by older 3.x versions, and profiles that went through earlier upgrades
- **Plugin content**: files that contain settings and entities of plugins, with and without the plugin present
- **Migration checks**: each migrated file loads in version 4, selected values match the source, and the source files are byte-identical before and after
- **Round trip of sequence files**: each corpus sequence, template and target is loaded and saved by version 4 and then loaded by a 3.x build; the entity tree and the stored values are compared
- **Both systems**: the migration tests run on Windows and Linux; the 3.x side of the round trip runs on Windows

Building the corpus is part of [h0-guardrails-fixtures-and-spikes](../04-milestones/h0-guardrails-fixtures-and-spikes.md).
