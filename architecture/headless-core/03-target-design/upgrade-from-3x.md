---
title: How a 3.x installation becomes version 4
tags:
  - design
  - installer
  - version-4
area: design
status: active
contentType: Conceptual
---

# How a 3.x installation becomes version 4

A 3.x user gets version 4 through the update check and installs it over 3.x, as with every earlier version (decision HD37 in [headless-decision-log](../02-decisions/headless-decision-log.md)). The first start copies and converts the 3.x data. The 3.x data stays as it was, which is the way back. Roadmap entry V65 completes this path, and no version 4 nightly is published before it.

## What stays as it is

The parts that make an upgrade seamless exist and are not changed:

- **Installer identity**: the package and the bundle keep their upgrade codes (`NINA.Setup/Product.wxs:50` and `NINA.SetupBundle/Bundle.wxs:22`), so version 4 replaces 3.x in the same folder with the same shortcuts
- **Update check**: 3.x asks one address per channel and offers any higher version (`NINA/ViewModel/VersionCheckVM.cs`)
- **User data at an upgrade**: the installer removes a data folder only when it is empty (`NINA.Setup/Product.wxs:371`)

## Who gets version 4 and when

The channel a user has chosen decides, as before:

| Channel | Gets version 4 with |
| --- | --- |
| Nightly | The first published version 4 nightly |
| Beta | The first version 4 beta |
| Release | The release of 4.0 |

A nightly user is therefore upgraded early, without choosing it. That is why the first nightly needs a working migration: V65 waits for the migration framework (V02) and the settings store (V03).

## What the user sees

An upgrade shows 3 things, in this order:

1. **Before the installation**: the release notes in the update window begin with what is different after the upgrade, above all that each plugin needs a version 4 build
2. **At the first start**: the migration runs and reports its result, see [user-data-migration](user-data-migration.md)
3. **After the migration**: a list of the plugins that were installed in 3.x, each with the state "available for version 4" or "not available yet". Available ones can be installed from there

## The way back to 3.x

A user whose plugins are missing can return, because the 3.x data is still there:

- **Steps**: uninstall version 4 and install 3.x; the installer refuses a downgrade over a higher version, as today
- **What is kept**: 3.x starts with its profiles, settings and plugins from before the upgrade. Changes made in version 4 stay in version 4
- **Sequences**: are shared and open in 3.x (decision HD11)
- **Update channel**: 3.x offers version 4 again at the next check. A user of the nightly channel changes to the release channel to stop this until 4.0; after that the user declines the update

## Fixes for 3.x after the first nightly

Both lines publish builds to the same channels for a while. The publishing workflow writes every published build to the nightly channel, betas and releases included (job `publish-nightly` in `.github/workflows/build-and-release.yml`). A 3.x fix would then replace the newer version 4 nightly there, and a user who asks for a nightly would get 3.x. The workflow therefore writes to a channel only when the build has a higher version than the one it offers. The same rule applies to the beta and release channels after 4.0.

## Plugins need no second repository

The plugin repository serves both versions as it is. It publishes every version of a manifest in one list, and the application filters by the minimum application version (`NINA.Plugin/PluginFetcher.cs`):

- **3.x**: skips a manifest with a minimum version of 4.0.0 or higher
- **Version 4**: has to skip a manifest below 4.0.0; V01 sets this limit
- **Not verified**: that the website returns all versions of a plugin and not the latest one only. Activity A7 checks it, because a plugin author who publishes for version 4 must not hide the 3.x version

## What a test has to show

One test covers the whole path on a clean Windows machine: install 3.x with a profile and a plugin, accept the update to version 4, check the migrated profile and the plugin list, uninstall, install 3.x again and find the profile and the plugin as they were.
