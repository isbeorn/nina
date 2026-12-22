---
title: What replaces Properties.Settings in version 4
tags:
  - target-design
  - settings
  - plugins
area: target-design
status: active
contentType: Conceptual
---

# What replaces Properties.Settings in version 4

Version 4 replaces the .NET user settings mechanism with an explicit settings store: one file per owner at a known path, typed access, safe use from several threads and a stated format version. The host and every plugin use it for application-scoped values. The change removes a Windows-era dependency, makes settings independent of the executable path and removes one obstacle to loading plugins concurrently. The owner decided the replacement as HD9 in [headless-decision-log](../02-decisions/headless-decision-log.md); interface names here are proposed.

## Why the current mechanism has to go

`Properties.Settings` causes 5 problems, of which the owner named the first two:

- **Not safe for concurrent use**: the host and all plugins share one configuration system and one file
- **Blocks concurrent plugin loading**: plugins load one after another today (`NINA.Plugin/PluginLoader.cs:332`), and the owner names the shared settings mechanism as one reason
- **Location depends on the executable path**: a different install folder means a different settings folder, see [persisted-and-public-wpf-types](../01-current-state/persisted-and-public-wpf-types.md)
- **One folder per application version**: every version needs an upgrade call (`NINA/App.xaml.cs:93-98`), and a plugin has to do the same for its own section
- **A damaged file affects everyone**: the host contains recovery code for a broken `user.config`, and all sections are in that one file

The file inspected on one development PC holds 21 sections, most of them from plugins.

## The store

The store is a headless service with one section per owner:

```csharp
public interface ISettingsStore {
    ISettingsSection<T> GetSection<T>(
        string owner, int version,
        IReadOnlyList<ISettingsUpgrade> upgrades)
        where T : class, new();
}

public interface ISettingsSection<T> {
    T Value { get; }              // immutable snapshot
    void Update(Func<T, T> change);
    Task Flush(CancellationToken token);
    event EventHandler Changed;
}
```

The design has 6 properties:

- **One file per owner**: `Settings/application.json` for the host and `Settings/plugins/<plugin identifier>.json` per plugin, under the version 4 data root
- **Typed**: a section is a record with `init` properties; the store serializes it
- **Safe for concurrent use**: `Value` returns a snapshot that never changes, so a reader sees no half-made update; `Update` gets the current snapshot, returns the next one and replaces it under the lock of the section. `Changed` is raised after the lock is released
- **Atomic writes**: a save runs shortly after a change on a background thread, and `Flush` waits for it at shutdown; it writes a temporary file and replaces the target, so a crash leaves the old or the new file
- **Versioned**: each file states a format version, and an owner passes its version and its upgrade steps when it opens the section, the same mechanism as in [user-data-migration](user-data-migration.md)
- **Isolated failure**: a file that cannot be read affects one owner, which starts with defaults after the file is set aside

The store targets `net10.0` and needs no `System.Configuration` package.

## The 15 host values

The host's values move into one typed section. They fall into 3 groups:

| Group | Values today |
| --- | --- |
| Startup and data | `DatabaseLocation`, `UseSavedProfileSelection`, `SaveQueueSize`, `HardwareAcceleration` |
| Updates and plugins | `AutoUpdateSource`, `PluginRepositories`, `UpdateSettings` |
| Window and appearance | `ApplicationFontFamily`, `FontStretch`, `FontStyle`, `FontWeight`, `WindowPlacement`, `SingleDockLayout`, `CollapsedSidebar`, `SGPServerEnabled` |

Three of them change in nature:

- **`UpdateSettings`**: exists only to trigger the per-version upgrade and is dropped
- **Font and window values**: belong to the WPF application, so the Windows layer owns that part of the section
- **`DatabaseLocation`**: becomes a path under the version 4 data root by default

## Plugin settings

A plugin has 2 scopes in version 4, each with one contract:

- **Profile-scoped**: `IPluginSettings` through the options accessor in `NINA.Profile`, as today
- **Application-scoped**: a section of the settings store, keyed by the plugin's identifier from its manifest

A plugin receives its section from the host. It does not locate a file, call an upgrade method or handle a damaged configuration.

A plugin that keeps values in `Properties.Settings` that are per profile in meaning should move them to the profile scope. The guide for plugin authors says so.

## Importing 3.x values

Two imports cover the old file:

- **Host**: the migration reads the host section of the selected `user.config` and writes `application.json`
- **Plugins**: the selected file is kept as `legacy-user.config`; a helper returns a plugin's old section as name and value pairs, and the plugin maps them once

A plugin that does not import starts with defaults. The helper is the only place where version 4 code reads the old format.

## What it unblocks

With no shared configuration system, 3 things become possible:

- **Concurrent plugin loading**: each plugin reads its own file
- **Headless hosts on any system**: no dependency on `System.Configuration` or on a Windows-style profile path
- **Tests with settings**: a test passes a store that points at a temporary folder
