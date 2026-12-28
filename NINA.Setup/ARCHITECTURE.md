# NINA.Setup Architecture

## Purpose

`NINA.Setup` is the WiX MSI packaging project for the application. It turns the built application and its runtime assets into an installable Windows package.

Build shape from `NINA.Setup.wixproj`:

- Project type: WiX v4 MSI package
- Output name: `NINASetup`
- References the built outputs of the main `NINA.*` runtime projects

## Packaging Model

The package definition is centered in `Product.wxs`.

`Directory.Build.props` enables optimization for `SignedRelease` on every platform. The release workflow builds the installer project directly with `Platform=x64`, so its C# project references inherit `x64` rather than the solution's `Any CPU` mappings. Optimization must not depend on those mappings.

From the code, the MSI is responsible for:

- installing the application under Program Files
- registering install location in the registry
- configuring major upgrades
- creating program-menu and desktop shortcuts
- creating `%LOCALAPPDATA%\\NINA` support folders
- registering Windows Error Reporting crash-dump settings for `NINA.exe`
- adding custom actions related to API firewall and URL ACL setup

## What Gets Packaged

`Product.wxs` does not just package `NINA.exe`. It explicitly includes:

- core project outputs through project references
- native SDK/runtime folders under `External/x64/*`
- utility files such as `Utility/ExifTool`
- database initialization and migration scripts
- localization folders
- sequencer example templates
- harvested documentation under `docs`

The file layout in the MSI mirrors the runtime layout expected by the executable and libraries.

## Upgrade File Replacement

`Product.wxs` schedules `REINSTALLMODE=amus` before `CostInitialize` in both MSI sequences. This must be a scheduled property assignment rather than a Property-table default because Burn supplies its own `REINSTALLMODE` value on the MSI command line. The scheduled assignment makes file costing replace every packaged file during upgrade and repair, including files that are missing, locally changed or report a higher version than the packaged file.

`Tests/InstallerUpgradeFileBehavior.ps1` verifies this through two isolated full-payload Burn bundles. It covers missing, lower-version, equal-version mismatch, higher-version and modified unversioned files. It also covers `Newtonsoft.Json.dll` as a third-party dependency and verifies that an unrelated sentinel is preserved. The harness uses test-only product, bundle, component, registry and install-directory identities and confirms that existing N.I.N.A. registrations and selected file hashes are unchanged after cleanup.

## Project References And Harvesting

`NINA.Setup.wixproj` references the built outputs of:

- `NINA`
- `NINA.Astrometry`
- `NINA.Core`
- `NINA.CustomControlLibrary`
- `NINA.Equipment`
- `NINA.Image`
- `NINA.MGEN`
- `NINA.PlateSolving`
- `NINA.Plugin`
- `NINA.Profile`
- `NINA.Sequencer`
- `NINA.WPF.Base`
- `nikoncswrapper`

Those references use `DoNotHarvest=True`, so the WiX authoring stays explicit. Documentation is the notable exception: the project uses `HarvestDirectory` to package `NINA/bin/<configuration>/net10.0-windows/win-x64/docs`.

## Published Payloads And ReadyToRun

The release workflow runs `.github/scripts/publish-application.ps1` in `ReadyToRun` mode, copies the generated documentation into the publish directory and signs the final rewritten NINA assemblies before packaging. It then passes that directory as `NinaPublishDir` to the WiX bundle build with `SignOutput=true` and `SignCertificateSha1` set. The MSI skips its application project references, takes every runtime file from the signed payload and signs the MSI, Burn engine and final bundle executable. This prevents an installer rebuild from substituting ordinary IL assemblies for the prepared native images. Without `NinaPublishDir`, the existing project-output packaging path remains available.

The publisher requires an empty destination and accepts `Baseline`, `ReadyToRun` or `ReadyToRunComposite`. It preserves the private Canon and Nikon SDK assets. `ReadyToRunComposite` remains an experimental publishing option; the installer includes `NINA.r2r.dll` whenever that file exists in the selected payload. Its component assemblies and native image must always come from the same publish operation.

The MSI records the selected publish path and preprocessor values in an incremental-build input. WiX otherwise checks file timestamps without noticing a changed publish directory, which can reuse a previous mode's MSI. The input also invalidates documentation harvesting when the selected payload changes.

For a local unsigned package, publish with `-Configuration Release`, copy the MkDocs site into `<publish>/docs` and build `NINA.Setup/NINA.Setup.wixproj` with `-p:Configuration=Release -p:Platform=x64 -p:NinaPublishDir=<absolute-publish-directory>`. For local signed publishes, use `-Configuration SignedRelease -Sign` with a code-signing certificate available in the local store and `signtool.exe` on `PATH` (pass `-CertThumbprint` and `-p:SignCertificateSha1` to select a specific certificate). Signing before publishing alone is insufficient because ReadyToRun rewrites the DLLs.

`ReadyToRun.pubxml` compiles only the assemblies built from this repository. Third-party assemblies are published exactly as their vendors ship them, because ReadyToRun rewrites an assembly and strips its Authenticode signature. The filter hooks into SDK-internal targets, so `publish-application.ps1` fails if `Newtonsoft.Json.dll` loses its vendor signature. `sign-files.ps1` signs the same set of assemblies plus `NINA.exe` and the `NINA.Core.resources.dll` translations in the culture folders. Keep both name lists in sync when a new project does not use the `NINA` prefix. `ReadyToRunComposite` still compiles every assembly.

## Dependency Position

This project sits at the packaging edge of the solution:

- it depends on nearly all runtime projects
- no runtime project depends on it

It should contain installer authoring and packaging rules, not application logic.

## Contribution Notes

- If a runtime feature requires a new shipped file or directory, verify both the executable project output and this WiX authoring.
- Keep the install layout aligned with the paths the runtime code expects, especially under `External`, `Database`, `Utility`, and `Sequencer`.
- Package behavior such as shortcuts, registry entries, and custom actions belongs here, not in the main application project.
- Keep the scheduled `REINSTALLMODE=amus` assignment before file costing. A Property-table default can be overwritten by the Burn command line and can cause a skipped higher-version file to be removed during a major upgrade.
