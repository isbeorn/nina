---
title: Which types are contracts for plugins in version 4
tags:
  - target-design
  - plugins
  - api
  - compatibility
area: target-design
status: active
contentType: Conceptual
---

# Which types are contracts for plugins in version 4

A plugin can reference every public type of 13 packages today, so every public type is a contract in practice. Version 4 names the types it supports (decision HD32) and separates what plugins call from what plugins implement. Decision HD18 in [headless-decision-log](../02-decisions/headless-decision-log.md) plans contracts to be stable after 4.0; this note says how that can hold. Roadmap entry V64 builds it.

## Two kinds of public type

Every public type of a plugin package is in one of 2 groups:

- **Supported**: listed in the API baseline of its package. A change follows HD18 and is named in the release notes
- **Unsupported**: public because another NINA assembly needs it, and marked with one attribute (working name `NinaInternalApi`). It can change in any version. An analyzer in the plugin packages warns when a plugin uses it

The list is a promise and not a lock. Reflection reaches every type, `internal` ones included, and NINA does not try to prevent it. A plugin that does so accepts that any version can break it, and the warning makes that a choice instead of an accident.

A type that no other assembly needs becomes `internal`. The start of the supported list is data and not opinion: every type that at least one published plugin references in [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md) is reviewed, and it is supported, replaced or dropped with a line in the guide.

## Interfaces that plugins call and interfaces they implement

Adding a member is safe for an interface that only NINA implements. It breaks every plugin that implements the interface. The scan counts who implements what:

| Contract | Plugins that implement it |
| --- | ---: |
| `IDeviceConsumer` and its kinds | 38 |
| `IEquipmentProvider` | 15 |
| `ISubscriber` | 15 |
| `ICamera` | 8 |
| `IFocuser` | 6 |
| `IStarDetection` | 4 |

Four rules follow:

1. **Each interface states its side**: called by plugins, or implemented by plugins. The API baseline records it
2. **Called interfaces may grow** in a minor version. Plugins and their tests do not implement them; the packages offer fakes for tests
3. **Implemented interfaces do not grow**: a new ability is a new, small interface that the host looks for, for example a camera that also offers a cooler ramp. A default member is allowed only when the default is right for every existing plugin
4. **Parameters travel in records**: an operation that is likely to get more inputs takes one request object, so a new input is a new optional property

Entities, view models and `PluginBase` are base classes. A new virtual member with a working default is allowed; a new abstract member is a break.

## How a break is made visible

The loader has 2 checks today, and both compare the version a plugin was built for:

- **Plugin too new**: the plugin needs a higher application version than the running one (`NINA.Plugin/PluginLoader.cs:379`)
- **Plugin too old**: the plugin was built for a version below NINA's plugin minimum version (`NINA.Plugin/PluginCompatibility.cs:87`), and the message asks for an update

The second check covers a contract break after 4.0. A release that breaks a supported contract in a way that affects published plugins can raise the plugin minimum version; the usage scan shows which plugins are affected. HD18 leaves that choice to each case, because the minimum version applies to every plugin and opens a new plugin folder. A second version number would repeat this check, so there is none.

## Which copy of an assembly loads

HD19 lets a plugin rely on the NINA packages and on the dependencies those packages declare publicly. It ships everything else. The load context follows from that with 3 cases:

| Assembly | Loads from | Reason |
| --- | --- | --- |
| NINA assemblies | Host | One type identity for every contract |
| Publicly declared dependencies, such as `Newtonsoft.Json`, `System.ComponentModel.Composition` and `CommunityToolkit.Mvvm` | Host, also when the plugin ships a copy | Attributes and types cross the boundary; a second copy makes a `[JsonProperty]` or an `[Export]` invisible to the host |
| Everything else | Plugin folder first, then host | The plugin's own version wins |

The list of the second case is generated from the package dependencies at build time. The loader logs a plugin that ships a copy from that list. When the plugin needs a higher version than the host has, the load fails with both versions in the message.

A version bump of a publicly declared dependency is a contract change, because every plugin gets it.

## Checks

Four checks keep the surface:

- **API baseline per package**, with the group and the side of each type (decision HD18)
- **A test plugin that is not rebuilt**: a plugin built against the 4.0 packages is stored as a binary, and CI loads and runs it on every later build. It is the only check that finds a binary break
- **A test plugin with its own copy** of `Newtonsoft.Json` and of a private dependency in 2 versions, for the load rules
- **The usage scan** of P22 against each contract change, so that the release notes name the affected plugins
