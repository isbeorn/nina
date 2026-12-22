---
title: "H1: version 4 data root, migration and settings store"
tags:
  - milestones
  - h1
  - migration
area: milestones
status: active
contentType: How-to
---

# H1: version 4 data root, migration and settings store

H1 is the first change on the version 4 line. It gives version 4 its own data location and plugin folder, builds the migration that fills it from 3.x and replaces `Properties.Settings` with the settings store. After H1, a version 4 nightly upgrades a 3.x installation and leaves the 3.x data untouched. Its work items, with the checks that complete each one, are tracked in [h1-work-items](../../work-items/h1/h1-work-items.md).

## Goal

Make every later format change safe: a data root that belongs to version 4, a migration framework with a test corpus and a settings mechanism that no longer depends on the executable path.

## Entry criteria

Three criteria:

- **`develop` is the version 4 line** (decision HD5 in [headless-decision-log](../02-decisions/headless-decision-log.md))
- **H0 corpus and spike answers exist**
- **The data folder is decided**: `v4` under the application data folder (decision HD10)

## Deliverables

Seven deliverables, designed in [user-data-migration](../03-target-design/user-data-migration.md), [settings-store](../03-target-design/settings-store.md) and [upgrade-from-3x](../03-target-design/upgrade-from-3x.md):

- **Path service**: one headless service that returns the version 4 folders; static path fields are removed
- **Plugin folder `4.0.0`**: the version value in `NINA.Plugin` is set, and the map of incompatible 3.x plugins is removed
- **Seamless upgrade from 3.x**: version 4 replaces 3.x through the normal update (decision HD37); no nightly is published before the upgrade and the way back are tested
- **Migration framework**: copy, staged migration, validation, record of what was migrated, and import on request
- **First migration steps**: path redirection and application settings, including `WindowPlacement` XML and WPF font settings from `user.config`; later milestones add theirs
- **Settings store**: host values moved, `CoreUtil.SaveSettings(ApplicationSettingsBase)` (`NINA.Core/Utility/CoreUtil.cs:311`) retired and the `System.Configuration` dependency removed from the host; `System.Runtime.Caching` (`NINA.Core/Utility/MicroCache.cs`) is independent of `System.Configuration` and stays portable on `net10.0`
- **Plugin settings section and import helper**: available to plugin authors as the first preview contract

## Exit gates

H1 is done when 7 things hold:

- **The corpus migrates**: every corpus file passes the migration tests
- **3.x is untouched**: after a version 4 first start, every file under the 3.x locations is byte-identical
- **Separate data**: a 3.x build and a version 4 build start alternately on a development machine, each with its own data and plugins
- **The upgrade works**: a 3.x installation becomes version 4 through the update check, and 3.x installed again finds its data as it was
- **No `Properties.Settings` in the host**: the dependency report shows 0 uses, down from 57
- **Settings survive a crash during save**: a test interrupts a write and the store loads the previous file
- **A failed migration is recoverable**: a test with a damaged 3.x profile ends with a clear report and a usable version 4 start

## Risks

- **A wrong settings file is imported**: the rule from H0 is tested on real machines; the import logs its choice
- **Users expect their plugins**: the first start explains that plugins are installed again for version 4, see HR1 in [headless-risks](../05-open-items/headless-risks.md)
- **Scope**: format cleanups from [cleanup-candidates](../03-target-design/cleanup-candidates.md) are not part of H1; H1 builds the mechanism they will use
