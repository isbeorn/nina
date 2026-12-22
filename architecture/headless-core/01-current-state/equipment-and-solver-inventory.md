---
title: What ties devices and plate solvers to Windows
tags:
  - current-state
  - inventory
  - equipment
  - platesolving
area: current-state
status: active
contentType: Reference
---

# What ties devices and plate solvers to Windows

`NINA.Equipment` talks to devices through 3 kinds of transport: Windows COM, native vendor libraries and network or serial protocols. Only the third kind is portable. The device abstractions themselves are nearly free of Windows types, but the classes that create vendor drivers live in `NINA.WPF.Base`, and 19 device classes open setup dialogs with WPF enums. `NINA.PlateSolving` is portable apart from one COM solver and one solver that assumes `cmd.exe`.

## Driver families and their transport

The repository shows the transport for each family. Whether a vendor offers a library for another platform is outside this inventory:

| Family | Transport | Portable in principle |
| --- | --- | --- |
| ASCOM COM, all device types | COM through `ASCOM.Com.DriverAccess`; drivers listed by `Profile.GetDrivers` (`NINA.Equipment/Utility/ASCOMInteraction.cs:45`) | No |
| ASCOM Alpaca | HTTP and UDP discovery through `ASCOM.Alpaca` (`Utility/AlpacaInteraction.cs`) | Yes |
| ZWO, QHY, Atik, FLI, SBIG, Moravian, PlayerOne, ASTPAN, Oasis | P/Invoke into a vendor library under `NINA/External/x64` | No, Windows binaries |
| Altair, ToupTek, Ogma, Omegon, Risingcam, MallinCam, SVBony | One shared wrapper pattern behind `IToupTekAlikeCameraSDK`, each with its own Windows library | No, Windows binaries |
| AllPro (`Equipment/MyFlatDevice/AllProSpikeAFlat.cs`) | P/Invoke via `SDK/FlatDeviceSDKs/AllPro/USBD.cs` into `NINA/External/x64/AllPro/` | No, Windows binaries |
| Canon | `EDSDK.dll`, 50 declarations | No |
| Nikon | Nikon modules loaded by `nikoncswrapper` through `kernel32` (`nikoncswrapper/NikonNative.cs:148`) | No |
| MGEN2, MGEN3 | FTDI and MGEN native libraries in `NINA.MGEN` | No, Windows binaries |
| Alnitak, Artesky, Pegasus flat panels | Serial port; the port is found through WMI | Serial yes, discovery no |
| PHD2, Direct guider | TCP, mount pulse guiding | Yes |
| MetaGuide | `user32` window messages plus a socket (`Equipment/MyGuider/MetaGuideGuider.cs:36-40`) | No |
| SkyGuard | TCP and HTTP; starts a Windows program | Partly |
| Weather sources, GNSS sources, planetarium programs | HTTP, TCP, serial NMEA | Yes |
| File camera, simulators, manual devices | Local logic | Yes |

The 7 wrappers of the ToupTek family contain `#if LINUX` branches. They were written with another platform in mind; nothing in the build uses those branches.

SBIG has one more Windows piece: a gRPC server on a named pipe that exposes the tracking sensor (`Equipment/MyCamera/SBIGCamera.cs:716`).

## How native libraries are loaded

Three mechanisms exist, all built on `kernel32`:

- **`NINA.Core` `DllLoader`**: builds `External/x64/<vendor>/<file>` under the application folder, calls `SetDllDirectory` and `LoadLibrary`; a later `DllImport` with the bare file name then resolves to the loaded module (`NINA.Core/Utility/DllLoader.cs:33-58`)
- **`NINA.MGEN` `DllLoader`**: a copy of the same logic (`NINA.MGEN/DllLoader.cs:22-72`)
- **`nikoncswrapper`**: `LoadLibrary`, `GetProcAddress` and a delegate per entry point

A failed load is logged and does not throw, so a missing library shows up at the first call into it. No project uses `NativeLibrary` or a `DllImport` resolver.

## WPF and GDI+ use outside the drivers

The device code uses WPF in 6 ways, each in a small number of files:

- **Setup dialogs**: 19 device classes call `IWindowService.ShowDialog` with `ResizeMode` and `WindowStyle` values, for example the 10 `AlpacaDirect*` classes and `PHD2Guider.cs:1291`
- **Message boxes**: `MyMessageBox` with WPF result enums in 5 device classes, for example `EDCamera.cs:616-670`
- **JPEG decoding**: live view frames from Canon and Nikon go through WPF `JpegBitmapDecoder` (`EDCamera.cs`, `NikonCamera.cs`)
- **Window handle**: `MoravianCamera.cs:124` passes the main window handle to a vendor dialog
- **Images on device classes**: `PHD2Guider.Image` is an `ImageSource`, `MGENGuider.Display` is a `BitmapSource`
- **Converters**: 3 XAML converters in `NINA.Equipment/Converter`

`System.Drawing` appears as plain geometry (`Size`, `Point`, `Rectangle`) in camera wrappers, and as real bitmap drawing in `NINA.MGEN`: `IMGEN.ReadDisplay` returns a `Bitmap` and `LEDState` has 6 `Color` properties (`NINA.MGEN/IMGEN.cs:46`, `NINA.MGEN/LEDState.cs:21-26`).

## Operating-system services

Device code uses WMI at 3 kinds of places and one window-message protocol:

- **USB hot-plug**: `Utility/UsbDeviceWatcher.cs:22-26` subscribes to WMI device-change events, behind the existing interface `IUsbDeviceWatcher`
- **Serial port lookup**: 3 flat panel SDKs query `Win32_PnPEntity`
- **Driver version**: `QHYCamera.cs:1846` reads the installed driver version
- **Window messages**: MetaGuide, as listed above

## Where vendor drivers get created

The classes that create vendor drivers are not in `NINA.Equipment`. They are the chooser view models in `NINA.WPF.Base`:

- **`CameraChooserVM`**: creates ZWO, Altair, Atik, FLI, QHY, 6 ToupTek-family variants, SBIG, Canon, Nikon, the file camera and the simulator (`NINA.WPF.Base/ViewModel/Equipment/Camera/CameraChooserVM.cs:58-347`)
- **`FilterWheelChooserVM`, `FocuserChooserVM`, `FlatDeviceChooserVM`, `GuiderChooserVM`, `WeatherDataChooserVM`**: the same pattern per device type
- **Telescope, dome, rotator, safety monitor and switch choosers**: ASCOM, Alpaca and plugin providers only

An extension point for this exists already. `IEquipmentProvider<T>` supplies devices from plugins, and 5 built-in families across 7 classes use provider classes (`NINA.Equipment/Interfaces/ViewModel/IEquipmentProvider.cs`).

## Plate solvers

Solvers divide into 3 groups by how they run:

| Solver | How it runs | Portable in principle |
| --- | --- | --- |
| ASTAP, PlateSolve2, PlateSolve3, All Sky Plate Solver | A user-chosen executable through `CLISolver.StartCLI` | Yes where the program exists for the platform |
| Local astrometry | `cmd.exe` starting Cygwin `bash.exe` (`NINA.Platesolving/Solvers/LocalPlateSolver.cs:28-29`) | No as written |
| PinPoint | COM activation by ProgID (`Solvers/Dc3PinPointSolver.cs:78`) | No |
| Astrometry.net online, TheSkyX | HTTP, TCP socket | Yes |

`PlateSolveProgress.Thumbnail` and `AstrometryPlateSolver.GetJobImage` use `BitmapSource`.

## What this means for the plan

Three conclusions shape [h4-equipment-and-solvers](../04-milestones/h4-equipment-and-solvers.md):

- **The abstractions can be headless**: device interfaces and mediator interfaces have no WPF member, except `IImagingMediator.SetImage`, `IImageControlVM.Image` and `IDockableVM.ImageGeometry`
- **Drivers divide cleanly by transport**: COM and vendor libraries go to core plugins; network, serial and simulator devices stay headless
- **Driver creation has to move to providers**: a headless chooser cannot name a Windows-only class
