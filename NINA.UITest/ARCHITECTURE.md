# NINA.UITest Architecture

## Purpose

`NINA.UITest` starts the built application and operates it like a user through [FlaUI](https://github.com/FlaUI/FlaUI) and Windows UI Automation. It covers what unit tests cannot see: startup, views that fail when they are shown, bindings of buttons and complete workflows across all projects. It is developer tooling and is not shipped with the application.

Each test starts its own application and takes several seconds, so the project is reserved for a few important workflows. Test details and edge cases in `NINA.Test`. The workflow runs them for every pull request, except the ones of the category `LocalOnly`, which take longer and only run locally.

## Structure

- `NinaApp` starts, operates and closes the application.
- `NinaTest` is the base class of the fixtures. It ends the application after each test and attaches its log to the result of a failed one.
- `SwitchSimulator` hosts two ASCOM Alpaca switch devices inside the test process, because the application has no simulated switch.
- `Assets/` contains sequences and other inputs, which are copied to the output.

The project builds `NINA`, but does not reference its assembly. Loading `NINA.Core` would write logs of the test process to the real user folder. Set `NINA_UITEST_EXECUTABLE` to test another build, for example an installed version.

## Isolation

`NinaApp` redirects the user folders of the application to a new folder in `%TEMP%/NINA.UITest` and creates a minimal profile there. The application gets the id of this profile. If the redirection failed, it would exit instead of opening a real profile. The folder is deleted after a passed test and kept after a failed one.

The profile searches for Alpaca devices on the port of the `SwitchSimulator` or on an unused one, so that a test never lists or connects a device of the network. The simulator only listens on the local computer. Tests only connect simulators.

## Writing Tests

- Find controls by their [automation id](../NINA/ARCHITECTURE.md#automation-ids), never by a localized text or a position. Add an id when a control has none.
- Operate controls through UI Automation patterns, never through the mouse or the keyboard. The window can then stay in the background and the computer remains usable.
- Wait for a state with `Get` or `WaitUntil`, never for a fixed time.
- Close the application with `CloseNina`. It checks the exit code and that the log contains no error. Errors that depend on the computer, such as a missing camera library, are listed in `NinaApp`.

The window is resized to 1920x1080 so that each run has the same layout. Windows reduces this to the size of the screen if that is smaller.

## Commands

The tests need a Windows session with a desktop.

```powershell
dotnet build NINA.UITest/NINA.UITest.csproj --configuration Debug
dotnet test NINA.UITest/NINA.UITest.csproj --configuration Debug --no-build
```
