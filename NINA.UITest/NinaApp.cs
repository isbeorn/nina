#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Exceptions;
using FlaUI.UIA3;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Application = FlaUI.Core.Application;

namespace NINA.UITest {

    /// <summary>
    /// Runs the built application with its own empty user folders and operates it through UI Automation. Only control patterns are used, never
    /// the mouse or the keyboard, so the tests do not depend on the window being in front.
    /// </summary>
    internal sealed class NinaApp {
        public const string SimulatorCameraId = "4C0BBF74-0D95-41F6-AAD8-D6D58668CF2C";

        private const int RequestTimedOut = unchecked((int)0x80131505);

        private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);
        private static readonly Size WindowSize = new(1920, 1080);

        /// <summary>
        /// The Canon library is not part of the repository, the plugin list and the earth rotation data come from the internet
        /// </summary>
        private static readonly string[] EnvironmentErrors = ["EDSDK.dll", "|PluginFetcher.cs|RequestManifests|", "|EarthRotationParameterUpdater.cs|"];

        private readonly UIA3Automation automation = new();
        private readonly string home;
        private readonly Application application;

        private NinaApp(string home, Application application) {
            this.home = home;
            this.application = application;
            automation.TransactionTimeout = RequestTimeout;

            MainWindow = WaitFor(FindMainWindow, "the main window", StartTimeout);
            SetWindowSize();
        }

        public Window MainWindow { get; }

        public string ImageDirectory => GetImageDirectory(home);

        public static NinaApp Start(SwitchSimulator? switches, params string[] arguments) {
            string home = Path.Combine(Path.GetTempPath(), "NINA.UITest", Guid.NewGuid().ToString("N"));
            string profileId = CreateUserFolders(home, switches);
            string executable = GetExecutable();

            var startInfo = new ProcessStartInfo(executable) {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(executable)
            };

            // Windows resolves the user folders of a process from these variables
            startInfo.Environment["USERPROFILE"] = home;
            startInfo.Environment["LOCALAPPDATA"] = Path.Combine(home, "AppData", "Local");
            startInfo.Environment["APPDATA"] = Path.Combine(home, "AppData", "Roaming");
            startInfo.Environment["TEMP"] = Path.Combine(home, "Temp");
            startInfo.Environment["TMP"] = Path.Combine(home, "Temp");

            // The id exists only in the test folders. If they were not used, NINA would exit instead of opening a real profile.
            startInfo.ArgumentList.Add("--profileid");
            startInfo.ArgumentList.Add(profileId);
            foreach (string argument in arguments) {
                startInfo.ArgumentList.Add(argument);
            }

            var application = Application.Launch(startInfo);
            try {
                return new NinaApp(home, application);
            } catch {
                application.Kill();
                ReportLogs(home);
                throw;
            }
        }

        /// <summary>
        /// Waits until the element exists in the main window or one of its dialogs and is enabled
        /// </summary>
        public AutomationElement Get(string automationId, TimeSpan? timeout = null) {
            return WaitFor(() => Find(MainWindow, automationId) is { IsEnabled: true } element ? element : null, automationId, timeout ?? DefaultTimeout);
        }

        public void Click(string automationId, TimeSpan? timeout = null) {
            var element = Get(automationId, timeout);

            // Buttons with a cancel function consist of two buttons, of which one is visible
            var button = element.Patterns.Invoke.IsSupported
                ? element
                : element.FindFirstDescendant(x => x.ByControlType(ControlType.Button)) ?? throw new InvalidOperationException($"{automationId} is not a button.");
            button.Patterns.Invoke.Pattern.Invoke();
        }

        public void SelectTab(string automationId) {
            var tab = Get(automationId).Patterns.SelectionItem.Pattern;
            tab.Select();
            WaitUntil(() => tab.IsSelected.Value, $"{automationId} to be selected");
        }

        public void SelectDevice(string connectorId, string deviceId) {
            string listId = $"{connectorId}_DeviceList";
            var list = Get(listId);
            var expansion = list.Patterns.ExpandCollapse.Pattern;

            var device = WaitFor(() => {
                // The list closes when another window gets active or the search for devices ends
                if (expansion.ExpandCollapseState.Value == ExpandCollapseState.Collapsed) {
                    expansion.Expand();
                }

                return list.FindAllDescendants(x => x.ByControlType(ControlType.ListItem)).FirstOrDefault(x => Find(x, deviceId) != null);
            }, $"device {deviceId} in {listId}", DefaultTimeout);
            device.Patterns.SelectionItem.Pattern.Select();
            expansion.Collapse();
        }

        public void SelectItem(string listId, int index) {
            var list = Get(listId);
            var expansion = list.Patterns.ExpandCollapse.Pattern;

            WaitUntil(() => {
                if (expansion.ExpandCollapseState.Value == ExpandCollapseState.Collapsed) {
                    expansion.Expand();
                }

                // The items disappear when the list is replaced
                var item = list.FindAllDescendants(x => x.ByControlType(ControlType.ListItem)).ElementAtOrDefault(index);
                item?.Patterns.SelectionItem.Pattern.Select();
                return item != null;
            }, $"item {index} in {listId}");
            expansion.Collapse();
        }

        /// <summary>
        /// Waits until the list shows a selected item whose name ends with this text. The list has to publish the shown text as its item status,
        /// because the items themselves are only known by their type.
        /// </summary>
        public void WaitForSelection(string listId, string text) {
            string? shown = null;
            try {
                WaitUntil(() => {
                    shown = Find(MainWindow, listId)?.Properties.ItemStatus.ValueOrDefault;
                    return shown?.EndsWith(text) == true;
                }, $"{text} in {listId}");
            } catch (TimeoutException ex) {
                throw new TimeoutException($"{ex.Message} It shows \"{shown}\".", ex);
            }
        }

        /// <summary>
        /// Enters the file name in the save dialog of Windows and confirms it
        /// </summary>
        public void SaveFile(string path) {
            GetInDialog(ControlType.Edit, "1001").Patterns.Value.Pattern.SetValue(path);
            GetInDialog(ControlType.Button, "1").Patterns.Invoke.Pattern.Invoke();

            // The listed files have numbers as ids too
            AutomationElement GetInDialog(ControlType type, string id) {
                return WaitFor(() => MainWindow.FindFirstDescendant(x => x.ByControlType(type).And(x.ByAutomationId(id))), $"{type} {id} in the save dialog", DefaultTimeout);
            }
        }

        /// <summary>
        /// Lists the errors in the log of this run, except the ones that depend on the computer and not on the code
        /// </summary>
        public IReadOnlyList<string> GetLoggedErrors() => GetLoggedErrors(home);

        /// <summary>
        /// Closes the application like a user does and returns its exit code
        /// </summary>
        /// <param name="confirmation">The button that answers the question whether to close</param>
        public int Close(string? confirmation = null) {
            Click("Main_Window_Close");
            if (confirmation != null) {
                Click(confirmation);
            }

            WaitUntil(() => application.HasExited, "NINA to exit", CloseTimeout);
            return application.ExitCode;
        }

        /// <summary>
        /// Ends the application if it still runs. The folders of a failed test are kept, because its log is attached to the result.
        /// </summary>
        public void CleanUp(bool failed) {
            if (!application.HasExited) {
                try {
                    WriteOpenDialogs();
                } finally {
                    application.Kill();
                }
            }

            application.Dispose();
            automation.Dispose();

            if (failed) {
                ReportLogs(home);
            } else {
                WaitUntil(DeleteUserFolders, "the folders of the test to be deleted");
            }
        }

        public static void WaitUntil(Func<bool> condition, string description, TimeSpan? timeout = null) {
            WaitFor(() => condition() ? new object() : null, description, timeout ?? DefaultTimeout);
        }

        /// <summary>
        /// Gives every run the same layout. Windows limits the size to the one of the screen.
        /// </summary>
        private void SetWindowSize() {
            MainWindow.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Normal);
            var transform = MainWindow.Patterns.Transform.Pattern;
            transform.Move(0, 0);
            transform.Resize(WindowSize.Width, WindowSize.Height);
            TestContext.Out.WriteLine($"Window {MainWindow.BoundingRectangle}");
        }

        private Window? FindMainWindow() {
            if (application.HasExited) {
                throw new InvalidOperationException($"NINA exited with code {application.ExitCode} during its start.");
            }

            // Requests to the splash screen or to a window that is still loading end in a timeout
            using var process = Process.GetProcessById(application.ProcessId);
            if (!process.MainWindowTitle.StartsWith("N.I.N.A.") || !process.Responding) {
                return null;
            }

            var window = automation.FromHandle(process.MainWindowHandle).AsWindow();
            return Find(window, "Main_Tab_Equipment") != null ? window : null;
        }

        private bool DeleteUserFolders() {
            try {
                Directory.Delete(home, true);
                return true;
            } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                // Another program, such as a virus scanner, still reads a new file
                return false;
            }
        }

        private void WriteOpenDialogs() {
            foreach (var dialog in MainWindow.ModalWindows) {
                var texts = dialog.FindAllDescendants(x => x.ByControlType(ControlType.Text)).Select(x => x.Name);
                TestContext.Out.WriteLine($"Open dialog: {string.Join(" ", texts)}");
            }
        }

        private static AutomationElement? Find(AutomationElement parent, string automationId) {
            return parent.FindFirstDescendant(x => x.ByAutomationId(automationId));
        }

        private static T WaitFor<T>(Func<T?> find, string description, TimeSpan timeout) where T : class {
            var elapsed = Stopwatch.StartNew();
            while (true) {
                try {
                    if (find() is { } result) {
                        TestContext.Out.WriteLine($"{DateTime.Now:HH:mm:ss.fff} Found {description} after {elapsed.ElapsedMilliseconds} ms");
                        return result;
                    }
                } catch (Exception ex) when (ex is TimeoutException or ElementNotAvailableException or COMException { HResult: RequestTimedOut }) {
                    // The application was busy or has just replaced the element
                }

                if (elapsed.Elapsed > timeout) {
                    throw new TimeoutException($"Waited {timeout.TotalSeconds:0} s for {description}.");
                }

                Thread.Sleep(100);
            }
        }

        private static string GetExecutable() {
            string path = Environment.GetEnvironmentVariable("NINA_UITEST_EXECUTABLE")
                ?? typeof(NinaApp).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(x => x.Key == "NinaExecutable").Value!;
            return File.Exists(path) ? Path.GetFullPath(path) : throw new FileNotFoundException("NINA has to be built before the UI tests run.", path);
        }

        private static string CreateUserFolders(string home, SwitchSimulator? switches) {
            string profiles = Path.Combine(GetDataDirectory(home), "Profiles");
            Directory.CreateDirectory(profiles);
            Directory.CreateDirectory(Path.Combine(home, "AppData", "Roaming", "Microsoft", "Windows", "Recent", "CustomDestinations"));
            Directory.CreateDirectory(Path.Combine(home, "Desktop"));
            Directory.CreateDirectory(Path.Combine(home, "Documents"));
            Directory.CreateDirectory(Path.Combine(home, "Pictures"));
            Directory.CreateDirectory(Path.Combine(home, "Temp"));
            Directory.CreateDirectory(GetImageDirectory(home));

            string id = Guid.NewGuid().ToString();
            CreateProfile(id, GetImageDirectory(home), switches).Save(Path.Combine(profiles, $"{id}.profile"));
            return id;
        }

        /// <summary>
        /// Contains only the settings that differ from the defaults. The elements have to be in alphabetical order.
        /// </summary>
        private static XElement CreateProfile(string id, string imageDirectory, SwitchSimulator? switches) {
            XNamespace profile = "http://schemas.datacontract.org/2004/07/NINA.Profile";
            XNamespace instance = "http://www.w3.org/2001/XMLSchema-instance";

            return new XElement(profile + "Profile",
                new XAttribute(XNamespace.Xmlns + "i", instance),
                // Only the simulator or nothing answers on this port, so that no device of the network gets into the lists
                switches == null
                    ? Settings("AlpacaSettings", ("DiscoveryDuration", "0.1"), ("DiscoveryPort", "32999"))
                    : Settings("AlpacaSettings", ("DiscoveryDuration", "1"), ("DiscoveryPort", $"{switches.DiscoveryPort}")),
                new XElement(profile + "Id", id),
                Settings("ImageFileSettings", ("FilePath", imageDirectory), ("FilePattern", "$$IMAGETYPE$$_$$FRAMENR$$"), ("FileType", "FITS")),
                new XElement(profile + "Name", "UI tests"),
                switches == null ? null : CreateSwitchHubSettings());

            XElement CreateSwitchHubSettings() {
                return new XElement(profile + "SwitchSettings",
                    new XAttribute(instance + "type", "SwitchSettings"),
                    new XElement(profile + "HubSettings",
                        new XElement(profile + "Devices",
                            Enumerable.Range(0, SwitchSimulator.DeviceCount).Select(device => new XElement(profile + "HubDeviceSettings",
                                new XElement(profile + "Id", SwitchSimulator.GetDeviceId(device)),
                                new XElement(profile + "SourceNumber", device + 1))))));
            }

            XElement Settings(string name, params (string Name, string Value)[] values) {
                return new XElement(profile + name,
                    new XAttribute(instance + "type", name),
                    values.Select(x => new XElement(profile + x.Name, x.Value)));
            }
        }

        private static string GetDataDirectory(string home) => Path.Combine(home, "AppData", "Local", "NINA");

        private static string GetImageDirectory(string home) => Path.Combine(home, "Images");

        private static string[] GetLogFiles(string home) {
            string directory = Path.Combine(GetDataDirectory(home), "Logs");
            return Directory.Exists(directory) ? Directory.GetFiles(directory, "*.log") : [];
        }

        /// <summary>
        /// Each entry starts with its time, further lines belong to its exception
        /// </summary>
        private static IEnumerable<string> ReadLogEntries(string home) {
            foreach (string file in GetLogFiles(home)) {
                using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                foreach (string entry in Regex.Split(reader.ReadToEnd(), @"^(?=\d{4}-\d{2}-\d{2}T)", RegexOptions.Multiline)) {
                    yield return entry.TrimEnd();
                }
            }
        }

        private static List<string> GetLoggedErrors(string home) {
            return ReadLogEntries(home).Where(x => x.Contains("|ERROR|") && !EnvironmentErrors.Any(x.Contains)).ToList();
        }

        private static void ReportLogs(string home) {
            foreach (string error in GetLoggedErrors(home)) {
                TestContext.Out.WriteLine(error);
            }

            foreach (string file in GetLogFiles(home)) {
                TestContext.AddTestAttachment(file, "NINA log");
            }
        }
    }
}
