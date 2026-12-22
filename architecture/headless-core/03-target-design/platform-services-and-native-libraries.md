---
title: How headless code uses the operating system and native libraries
tags:
  - target-design
  - platform
  - native
area: target-design
status: active
contentType: Conceptual
---

# How headless code uses the operating system and native libraries

Headless code touches the operating system in 3 ways: through services such as serial port discovery, through native libraries and through the file system. Version 4 puts each service behind a platform service with one implementation per system, loads native libraries through one neutral loader and takes every path from one place. Interface names in this note are proposed.

## Platform services

A platform service is a contract in a headless assembly with a Windows implementation in `NINA.Core.Windows` (working name) and a portable or empty implementation beside the contract:

| Service | Today | Windows | Other systems |
| --- | --- | --- | --- |
| Serial port discovery | WMI query (`NINA.Core/Utility/SerialCommunication/SerialPortProvider.cs:42`) | WMI, with device descriptions | `SerialPort.GetPortNames`, names only |
| USB device watcher | WMI events behind `IUsbDeviceWatcher` | As today | No events; the device list refreshes on request |
| System information | WMI query in `Logger.cs:97` | Base class library memory information | Same |
| External process start | `Process.Start` | As today | `Process.Start` without shell verbs |
| File unblocking | NTFS stream removal in the plugin loader | As today | Nothing to do |
| Driver version lookup | WMI in `QHYCamera.cs:1846` | Stays inside the Windows driver | Not applicable |

Four uses are not services because they belong to the host and leave the libraries:

- **Single-instance signalling**: `ProfileService.ActivateInstanceWatcher` takes a `Window` and named wait handles (`NINA.Profile/ProfileService.cs:466-493`); it moves to the `NINA` executable
- **Detached setup launch**: `InvokeProcess` (`NINA.Core/Utility/InvokeProcess.cs:83-92`), whose sole caller is `NINA/ViewModel/VersionCheckVM.cs:109`, moves to the `NINA` Windows executable
- **Monitor metrics**: `user32` calls for window placement move to `NINA.Core.WPF`
- **Window handles for vendor dialogs**: stay inside the vendor's core plugin

## One loader for native libraries

Three copies of a `kernel32`-based loader exist today, see [equipment-and-solver-inventory](../01-current-state/equipment-and-solver-inventory.md). Version 4 has one loader in `NINA.Core` built on `System.Runtime.InteropServices.NativeLibrary`:

- **Resolution**: each assembly with P/Invoke registers a resolver that maps a library name to a file under `External/<rid>/<folder>` using a portable runtime identifier mapped from `OperatingSystem.Is*()` and `RuntimeInformation.ProcessArchitecture` (decision HD30); it does not use raw `RuntimeInformation.RuntimeIdentifier`, which returns distro-specific values such as `ubuntu.24.04-x64` on Linux
- **Plugin-local resolution**: `PluginAssemblyLoadContext` overrides `LoadUnmanagedDll` and hooks `ResolvingUnmanagedDll` anchored to the plugin's own assembly directory, so updated core plugins resolve native binaries from their own folder rather than `AppDomain.CurrentDomain.BaseDirectory`
- **File names per system**: the resolver applies the platform's naming, so one `DllImport` name serves `.dll`, `.so` and `.dylib`
- **Failure**: a missing library throws at first use with the path that was tried, instead of logging and continuing
- **Architecture-neutral**: the 32-bit `x86` branch and `DllLoader.IsX86` go away, and no resolver or path hardcodes `x64`, so `win-arm64`, `linux-arm64` and `osx-arm64` work without loader changes once binaries exist

## Which native libraries need a Linux build

Decision HD2 needs the headless test suite and a simulated sequence on Linux (`linux-x64`). That requires a `linux-x64` build of the libraries that headless code calls on that path:

| Library | Used for | Needed for the Linux gate |
| --- | --- | --- |
| SOFA | Astrometry (`NINA.Astrometry/SOFA.cs`) | Yes |
| NOVAS, with the ephemeris file | Astrometry (`NINA.Astrometry/NOVAS.cs`) | Yes |
| CFITSIO | Reading FITS files and compressed FITS | Yes, if the test suite reads FITS |
| SQLite | The database | Bundled by `Microsoft.Data.Sqlite` (decision HD29) |
| LibRaw | Reading DSLR raw files | Only for raw-file tests |
| Vendor SDKs, FTDI, MGEN | Real devices | No; core plugins |

SOFA and NOVAS are distributed as C source by their authors, and CFITSIO and LibRaw are open-source libraries. Their build scripts take the target architecture as a parameter so `arm64` builds follow the same process once needed (decision HD30). SQLite native binaries for `x64` and `arm64` across Windows, Linux and macOS arrive through `Microsoft.Data.Sqlite` (`SQLitePCLRaw.bundle_e_sqlite3`). Building and updating the remaining native binaries is tracked as HR6 in [headless-risks](../05-open-items/headless-risks.md).

## Paths and files

Paths come from one service instead of static fields and string literals:

- **Data root**: one service returns the version 4 data folders; `CoreUtil.APPLICATIONTEMPPATH` and the static profile folder go away
- **User folders**: defaults for images and sequences still come from `Environment.SpecialFolder`, which yields the home folder structure of each system
- **Separators**: paths are built with `Path.Combine`; literals with a backslash are found by a test on Linux, since a text search does not find them reliably
- **Case**: Linux file systems distinguish case; resource names, plugin folder names and file extensions are compared the way the file system does

## The database

`NINADbContext` uses Entity Framework 6 with `System.Data.SQLite` today (`NINA.Core/Database/NINADbContext.cs:22-23`). By decision HD29, version 4 replaces that pair with `Microsoft.Data.Sqlite` (MIT license, bundled portable binaries for `x64` and `arm64` on Windows, Linux and macOS via `SQLitePCLRaw.bundle_e_sqlite3`).

The 9 tables and 15 SQL migration scripts under `NINA/Database` run directly on `Microsoft.Data.Sqlite` without Entity Framework 6. [h0-guardrails-fixtures-and-spikes](../04-milestones/h0-guardrails-fixtures-and-spikes.md) verifies the migrated schema and catalog queries on Linux.

## Plate solvers and other programs

Solvers that start a program keep working where the program exists: the user chooses the executable. Two solvers are Windows-only by construction and leave the headless package: PinPoint (COM) and the Cygwin-based local solver. Whether they become core plugins is open, see [headless-open-questions](../05-open-items/headless-open-questions.md). A local solver that calls `solve-field` directly is the natural form on Linux; whether to add it is outside decision HD2.

ExifTool is a third program and not a solver. `BaseImageData` starts the bundled `Utility/ExifTool/exiftool.exe` to read the sensor temperature of raw files (`NINA.Image/ImageData/BaseImageData.cs:177`). `NINA.Image` becomes headless, so roadmap entry V36 decides between the ExifTool of the system on Linux and a metadata reader in `Magick.NET-Q16`. Without either, the header has no sensor temperature and the log says so.
