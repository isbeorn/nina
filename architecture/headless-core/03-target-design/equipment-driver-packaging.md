---
title: How device drivers are divided between the headless package and core plugins
tags:
  - target-design
  - equipment
  - drivers
area: target-design
status: active
contentType: Conceptual
---

# How device drivers are divided between the headless package and core plugins

`NINA.Equipment` keeps the device contracts, the portable drivers and the simulators and becomes headless. Every driver that needs COM, a vendor binary or a Windows service becomes a core plugin: one plugin per vendor family and one for ASCOM COM (decision HD16 in [headless-decision-log](../02-decisions/headless-decision-log.md)). Core plugins are bundled with the installer, can be updated from the plugin repository and reach the application through device providers, like any other plugin. The move starts in 3.x, see [core-driver-plugins-in-3x](../04-milestones/core-driver-plugins-in-3x.md).

## Which driver goes where

The transport decides the place, see the family table in [equipment-and-solver-inventory](../01-current-state/equipment-and-solver-inventory.md):

| Driver family | Transport | Place in version 4 |
| --- | --- | --- |
| ASCOM Alpaca, all device kinds | HTTP | `NINA.Equipment` |
| Simulators and file cameras | None | `NINA.Equipment` |
| PHD2, other network guiders, planetarium links | TCP or HTTP | `NINA.Equipment` |
| Serial devices on a managed serial port | Serial port | `NINA.Equipment` |
| Weather sources over HTTP | HTTP | `NINA.Equipment` |
| ASCOM COM, all device kinds | COM | Core plugin |
| Vendor SDKs for cameras, filter wheels, focusers and flat devices | Native binary | One core plugin per vendor |
| Devices on a native FTDI library, including the MGEN transport | Native binary | Core plugin of the vendor; the MGEN protocol in `NINA.MGEN` stays headless |
| MetaGuide | Window messages | Core plugin |

Seven SDK wrapper files already contain branches for Linux. A core plugin of a vendor that ships Linux libraries can later get a Linux build without any change to the headless packages.

## How ASCOM divides

One set of ASCOM device classes serves COM and Alpaca today. `GetInstance()` in 10 classes chooses between a COM object and an Alpaca client (`NINA.Equipment/Equipment/MyCamera/AscomCamera.cs:887-893`), and `AscomDevice.cs` has 4 more branches. Both kinds share an ASCOM interface, so only the creation has to divide. Names are proposed:

```csharp
public interface IAscomConnection<TDevice> {
    string Id { get; }
    string Name { get; }
    string Category { get; }
    TDevice Create();
    bool HasSetupDialog { get; }
    void ShowSetupDialog();
}
```

| Part | Place |
| --- | --- |
| `AscomDevice` and the 10 device classes, which take a connection | `NINA.Equipment` |
| Alpaca connections and discovery | `NINA.Equipment` |
| COM connections, the driver list in `ASCOMInteraction`, the setup dialog call and the package `ASCOM.Com.Components` | Core plugin |

The alternative, a copy of the 10 classes in the plugin, doubles the code that needs the async contracts later. Roadmap entry P25 makes the division inside `NINA.Equipment`, and P20 moves the COM part. Four switch classes and 7 sequencer triggers import `ASCOM.Com.DriverAccess` without an apparent use; P25 removes the import.

## What a core plugin is

A core plugin differs from a third-party plugin in 4 ways and in nothing else:

- **Maintained with NINA**: its source is in the NINA repository and it is built by the same workflow
- **Bundled**: the installer ships it, so a fresh or offline installation has every driver
- **Updatable**: a newer version from the plugin repository replaces the bundled one, so a vendor SDK update needs no NINA release
- **Disabled, never uninstalled**: a user can disable it; the bundled copy stays in the installation, so an upgrade of NINA finds every core plugin in place. Third-party plugins have no disable switch and are uninstalled (decision HD21)

It uses the same contracts as any plugin: a manifest, `IEquipmentProvider` and, for its settings, the stores in [settings-store](settings-store.md).

## Two plugin locations and one precedence rule

The loader reads only the user plugin folder today. Core plugins add a second location:

- **Bundled location**: a folder in the installation directory, written by the installer and never by the application
- **User location**: `Plugins/4.0.0` under the version 4 data root, where repository updates arrive
- **Precedence**: when a core plugin exists in both, the higher version loads; removing the user copy restores the bundled one

The rule keeps the installation directory read-only at run time, which matters for installations under a protected program folder.

## Where an update may come from

A core plugin is part of NINA, so its updates have one source. Decision HD36 sets the rule, and roadmap entry P27 builds it:

- **Source**: the plugin manager offers a version of a core plugin only from the NINA plugin repository; a manifest with the same identifier from a repository that a user added is ignored
- **Checksum**: the manifest has a SHA256 checksum, and the installation stops when the download does not match. The plugin installer compares checksums today and also accepts older algorithms (`NINA.Plugin/PluginInstaller.cs:214-226`), which stay valid for other plugins
- **After a refused update**: the installed version stays in use and the plugin manager shows the reason
- **No further check at start**: the user folder belongs to the user, like the folder of every other plugin

## When a core plugin does not load

A core plugin should never fail to load. If one does, the loader handles it like any plugin: it shows an error notification, writes a log entry and lists the plugin as failed (`NINA.Plugin/PluginLoader.cs:420-436` and `:452-473`). The devices of that vendor are then missing from the choosers until the cause is fixed.

## Device providers replace hard-coded lists

Chooser view models create most vendor drivers by name today (`NINA.WPF.Base/ViewModel/Equipment/Camera/CameraChooserVM.cs:102-117`), which is why a class in the application layer references vendors.

Seven built-in drivers already use `IEquipmentProvider`. Version 4 uses it for every driver:

- **One provider per family and device kind**: it returns the devices it finds
- **Portable providers**: live in `NINA.Equipment` and are found by the loader in that assembly, as today (`NINA.Plugin/PluginLoader.cs:720-732`)
- **Choosers only enumerate**: a chooser asks every provider and knows no vendor

A headless host on Linux then lists simulators, Alpaca devices and network devices. Core plugins that are Windows-only are skipped there by the loader's assembly rule in [headless-plugin-system](headless-plugin-system.md).

## Setup dialogs

Nineteen device classes open a WPF dialog from `SetupDialog()`. The device contract keeps the method, and the driver uses the dialog seam from [ui-seams](ui-seams.md):

- **Interactive setup dialogs with their own view model**: request a dialog for it; the view lives in the plugin's UI part or in the Windows layer
- **ASCOM COM and vendor setup dialogs**: stay inside the core plugin, which may use a window handle
- **Without a UI**: interactive setup dialogs fail with an error that names the device; operational status and progress views (such as plate-solving status and meridian flip progress) are optional no-ops that log status

## Images, sizes and handles in driver code

Driver code uses GDI+ and WPF types at a few places. Each gets the neutral type from [neutral-value-types](neutral-value-types.md):

- **JPEG frames from DSLR drivers**: decoded by the image library's decoder, not by WPF
- **Sizes and points in SDK wrappers**: integers or the pixel core's types
- **Guider display images**: pixel buffers

## Native binaries

Vendor binaries move with their drivers. Each core plugin owns its vendor's `External/<rid>` folder and resolves it through the native loader from [platform-services-and-native-libraries](platform-services-and-native-libraries.md) (decision HD30). The headless packages contain no vendor binary.

## Windows platform services

Three services are Windows-only and are not drivers: the WMI-based USB watcher, serial port descriptions from WMI and file unblocking. They live in a small Windows assembly with the working name `NINA.Core.Windows`, which the application registers. Core plugins use them through the headless contracts.

## What stays open

Details of the core plugin model are listed in [headless-open-questions](../05-open-items/headless-open-questions.md): where the disabled state is stored and which families share a plugin. The device views of a vendor move into its core plugin (decision HD28).
