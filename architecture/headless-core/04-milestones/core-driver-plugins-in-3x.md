---
title: "Prework on 3.x: vendor drivers become core plugins"
tags:
  - milestones
  - drivers
  - plugins
  - prework
area: milestones
status: active
contentType: How-to
---

# Prework on 3.x: vendor drivers become core plugins

The owner decided that each Windows driver family becomes a core plugin and that this starts in the 3.x nightly cycle (decision HD16 in [headless-decision-log](../02-decisions/headless-decision-log.md)). This note describes that prework. It is the one piece of the headless plan that changes 3.x, and it tests the mechanism that version 4 depends on with real hardware before the version 4 line opens. Its work items, with the checks that complete each one, are tracked in [hp-work-items](../../work-items/hp/hp-work-items.md).

## Goal

Every vendor driver and the ASCOM COM driver live in plugin assemblies that the plugin loader loads. `NINA.Equipment` no longer names a vendor. The installer ships all of them, and the plugin repository can update each one.

## What exists today

The mechanism is half built:

- **Seven providers**: ASTPAN, Moravian (camera and filter wheel), Player One, SBIG (camera and filter wheel) and SVBony are `IEquipmentProvider` classes inside `NINA.Equipment/SDK`
- **Loader support**: the loader composes providers from the equipment assembly (`NINA.Plugin/PluginLoader.cs:720-732`) and from plugins (`:556`)
- **Choosers use providers**: `DeviceChooserVM` takes `IEquipmentProviders<T>` (`NINA.WPF.Base/ViewModel/Equipment/DeviceChooserVM.cs:42`)
- **Hard-coded rest**: the other vendors and ASCOM are created by name in the chooser view models, see [equipment-and-solver-inventory](../01-current-state/equipment-and-solver-inventory.md)
- **One plugin location**: the loader reads the user plugin folder only; there is no location for plugins that ship with the application

## Deliverables

Eleven deliverables:

- **Providers for every family**: each remaining vendor and ASCOM COM gets `IEquipmentProvider` classes; choosers stop naming vendors
- **ASCOM device classes separated from COM**: the shared classes take a connection, so that COM can move and Alpaca can stay, see [equipment-driver-packaging](../03-target-design/equipment-driver-packaging.md)
- **One plugin assembly per family**: driver classes, SDK wrappers and native binaries move out of `NINA.Equipment` into the family's plugin project; host registrations of vendor types such as `ISbigSdk` and `SbigSdk` (`NINA/Utility/IoCBindings.cs:262`) are removed from the executable
- **A bundled plugin location**: a folder in the installation directory that the loader reads in addition to the user plugin folder
- **A precedence rule**: when the same core plugin exists bundled and in the user folder, the higher version loads
- **A disabled state**: a user can disable a core plugin; a disabled plugin is not loaded at the next start, and its drivers are not offered; third-party plugins have no such switch
- **No uninstall**: the plugin manager offers no uninstall for a core plugin; removing a repository update restores the bundled version
- **One source of updates**: a core plugin updates only from the NINA plugin repository, with a SHA256 checksum, see [equipment-driver-packaging](../03-target-design/equipment-driver-packaging.md)
- **Repository entries**: each core plugin has a manifest for the plugin repository, published as activity A6, so that an update can arrive without a NINA release
- **Installer and build**: the installer ships the bundled folder; the vendor `External/x64` folders are copied by the plugin projects
- **Device views in view slots**: the views of vendor devices move into their plugins and register under the device view slots, and the 5 device selectors lose their type tests (decision HD28)

## Rules the owner settled

Decision HD21 in [headless-decision-log](../02-decisions/headless-decision-log.md) fixes 3 rules for a core plugin:

- **Disable, not uninstall**: a user can disable a core plugin and cannot uninstall it, because uninstalling complicates upgrades of the installation
- **Core plugins only**: third-party plugins get no disable switch; they are uninstalled, as today
- **Failure**: a core plugin should never fail to load; if one does, it follows the established pattern: error notification, log entry and a failed entry in the plugin list (`NINA.Plugin/PluginLoader.cs:420-436`)

## Details that need a decision during the work

Two details are not settled and are listed in [headless-open-questions](../05-open-items/headless-open-questions.md) (vendor setup dialogs and settings views are settled by decision HD28: they move into the core plugins under the device view slots):

- **Where is the disabled state stored?** The loader has no such state today; in 3.x it needs a host setting, in version 4 the settings store
- **Which families share a plugin?** Camera, filter wheel and focuser SDKs of one vendor belong together; the ToupTek-alike brands share one wrapper

## Exit gates

The prework is done when 7 things hold:

- **No vendor in the core**: `NINA.Equipment`, `NINA.WPF.Base` and the application reference no vendor SDK type
- **Device list unchanged**: on test machines, the device choosers list the same devices as the build before the change
- **Hardware pass**: nightly testers confirm connect, expose and disconnect per vendor family
- **Offline installation**: a fresh installation without network access offers every driver
- **Update path**: a core plugin with a higher version in the user folder replaces the bundled one, and removing it restores the bundled one
- **Disable and enable**: a disabled core plugin is not loaded after a restart and offers no devices; enabling it restores them; an upgrade of NINA keeps the state
- **Licenses**: `ThirdPartyLicensesView.xaml` and `3rd-party-licenses.txt` still list every vendor SDK

## What it costs in 3.x

The owner accepted one cost: public driver classes change their assembly within 3.x. A 3.x plugin that references a vendor wrapper class from `NINA.Equipment` stops loading until it is rebuilt.

- **Limit**: the release notes of the nightly name the moved namespaces
- **Measured**: 4 published plugins reference a vendor class: Lens AF (`EDCamera`, `NikonCamera`, `EDSDKLib`), ASA Tools (`EDSDKLib`), InfluxDB Exporter (`QHYCamera`) and SkyFlats (a Pegasus Astro type); see [published-plugin-usage-scan](../../plugin-usage-scan/published-plugin-usage-scan.md)

## What it gives version 4

Four things carry over to the version 4 line:

- **`NINA.Equipment` without vendor code**: what remains is contracts, Alpaca, network and serial devices and simulators, which is the headless package of [equipment-driver-packaging](../03-target-design/equipment-driver-packaging.md)
- **Proof of the provider model on real hardware** before any other restructuring
- **Ported plugins from day one**: the core plugins are the first plugins rebuilt for version 4
- **A smaller [h4-equipment-and-solvers](h4-equipment-and-solvers.md)**: it no longer moves drivers

## Risks

- **Load failures become driver failures**: a plugin that does not load removes a whole vendor; it is reported through the established pattern, and the hardware pass per family exists so that it does not occur in a release
- **Start-up time**: more assemblies and load contexts at start; measured before and after
- **Native library resolution**: each plugin resolves its own binaries; the shared loader copies in [equipment-and-solver-inventory](../01-current-state/equipment-and-solver-inventory.md) have to work from a plugin folder
