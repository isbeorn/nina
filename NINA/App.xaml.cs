#region "copyright"
/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors 

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/
#endregion "copyright"
using NINA.Astrometry;
using NINA.Core.Locale;
using NINA.Core.MyMessageBox;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.Utility;
using NINA.View;
using NINA.ViewModel;
using NINA.ViewModel.Interfaces;
using Nito.AsyncEx;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Configuration;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace NINA {

    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application {
        [DllImport("kernel32.dll")]
        static extern bool AttachConsole(uint dwProcessId);
        [DllImport("kernel32.dll")]
        static extern bool FreeConsole(uint dwProcessId);
        const uint ATTACH_PARENT_PROCESS = 0x0ffffffff;
        // Microsoft recommends positive, non-zero process exit codes for errors to avoid negative exit codes.
        // https://learn.microsoft.com/en-us/dotnet/api/system.environment.exitcode?view=net-10.0
        const int STARTUP_ERROR_EXIT_CODE = 1;

        private CommandLineOptions _commandLineOptions;
        private ProfileService _profileService;
        private IMainWindowVM _mainWindowViewModel;

        // Runs before Main. Methods that were compiled during the last start are compiled ahead of time on a second thread
        static App() {
            ProfileOptimization.SetProfileRoot(CoreUtil.APPLICATIONTEMPPATH);
            ProfileOptimization.StartProfile("startup.jitprofile");

            // The virus scanner checks every library that it does not know yet, for example after an update, as soon as it is opened.
            // Open them in parallel, so that the UI thread does not wait for one check after the other.
            Task.Run(() => Parallel.ForEach(
                Directory.GetFiles(AppContext.BaseDirectory, "*.dll"),
                new ParallelOptions { MaxDegreeOfParallelism = 4 },
                file => File.OpenHandle(file).Dispose()));
        }

        private Exception InitializeUserSettings() {
            Exception userSettingsException = null;
            Configuration config;
            bool backupWasRestored = false;
            string originalFileName = string.Empty;
            string backupFileName = string.Empty;
            try {
                config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal);
                NINA.Properties.Settings.Default.GetPreviousVersion("UpdateSettings");
                try {
                    if (config.HasFile) {
                        var backup = config.FilePath + ".bkp";
                        File.Copy(config.FilePath, backup, true);
                    }
                } catch (Exception) { }
            } catch (ConfigurationErrorsException configException) {
                try {
                    userSettingsException = configException;
                    File.Delete(configException.Filename);

                    var backup = configException.Filename + ".bkp";
                    if (File.Exists(backup)) {
                        File.Copy(backup, configException.Filename, true);
                        backupFileName = backup;
                        originalFileName = configException.Filename;
                        backupWasRestored = true;
                    }
                } catch (Exception configRestoreException) {
                    userSettingsException = configRestoreException;
                }
            }

            try {
                if (NINA.Properties.Settings.Default.UpdateSettings) {
                    NINA.Properties.Settings.Default.Upgrade();
                    NINA.Properties.Settings.Default.UpdateSettings = false;
                    CoreUtil.SaveSettings(NINA.Properties.Settings.Default);
                }
            } catch (ConfigurationErrorsException configException) {
                try {
                    userSettingsException = configException;
                    if (configException?.Filename != null && File.Exists(configException.Filename)) {
                        File.Delete(configException.Filename);
                    }
                    if (backupWasRestored) {
                        // Backup was restored but it still failed to load. Both files must be corrupted
                        if (File.Exists(originalFileName)) {
                            File.Delete(originalFileName);
                        }
                        if (File.Exists(backupFileName)) {
                            File.Delete(backupFileName);
                        }

                    }

                    // App restart is required, as even after deleting the configuration files the configuration manager still tries to use the old values
                    _profileService.Release();
                    var startInfo = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false };
                    Process.Start(startInfo);
                    Application.Current.Shutdown();
                } catch (Exception configDeleteException) {
                    userSettingsException = configDeleteException;
                }
            }

            return userSettingsException;
        }

        private void StartupActions() {
            _ = new EarthRotationParameterUpdater().Update();
        }

        protected override void OnStartup(StartupEventArgs e) {
            AttachConsole(ATTACH_PARENT_PROCESS);
            _commandLineOptions = new CommandLineOptions(e.Args);
            FreeConsole(ATTACH_PARENT_PROCESS);
            if (_commandLineOptions.HasErrors) {

                Shutdown(STARTUP_ERROR_EXIT_CODE);
                return;
            }

            if (_commandLineOptions.Debug) {
                CoreUtil.DebugMode = _commandLineOptions.Debug;
            }

            Current.DispatcherUnhandledException += Current_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            var userSettingsException = InitializeUserSettings();

            // The first database query of a start is slow. Its result is needed soon on the UI thread
            _ = Task.Run(() => AstroUtil.DeltaT(DateTime.Now));

            _profileService =
                //TODO: Eliminate Smell by reversing direction of this dependency
                (ProfileService)Current.Resources["ProfileService"];

            ToolTipService.ShowDurationProperty.OverrideMetadata(typeof(DependencyObject), new FrameworkPropertyMetadata(Int32.MaxValue));

            _profileService = (ProfileService)Current.Resources["ProfileService"];

            var startWithProfileId = _commandLineOptions.ProfileId;
            if (!_profileService.TryLoad(startWithProfileId)) {
                var profileExists = _profileService.Profiles.Any(x => x.Id.ToString() == startWithProfileId);
                if (profileExists) {
                    ProfileService.ActivateInstanceOfNinaReferencingProfile(startWithProfileId);
                    Shutdown();
                } else {
                    Logger.Error($"Profile {startWithProfileId} was not found. Available profiles: {string.Join(", ", _profileService.Profiles.Select(x => x.Id))}");
                    Shutdown(STARTUP_ERROR_EXIT_CODE);
                }
                return;
            }
            this.RefreshJumpList(_profileService);

            _profileService.CreateWatcher();

            Logger.SetLogLevel(_profileService.ActiveProfile.ApplicationSettings.LogLevel);
            Notification.ConfigurePosition(_profileService.ActiveProfile.ApplicationSettings.NotificationWorkArea, _profileService.ActiveProfile.ApplicationSettings.NotificationCorner);

            if (e.Args.Length > 0) {
                Logger.Info("Launched with command line arguments: " + string.Join(" ", e.Args));
            }

            if (userSettingsException != null) {
                Logger.Error("There was an issue loading the user settings and the application tried to delete the file and reload default settings.", userSettingsException);
            }

            EventManager.RegisterClassHandler(typeof(TextBox),
                TextBox.GotFocusEvent,
                new RoutedEventHandler(TextBox_GotFocus));


            if (!NINA.Properties.Settings.Default.HardwareAcceleration || _commandLineOptions.DisableHardwareAcceleration) {
                Logger.Info("Disabling Hardware Acceleration");
                NINA.Properties.Settings.Default.HardwareAcceleration = false;
                RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            }

            ProfileSelectView profileSelectionWindow = null;
            ProfileSelectVM profileSelection = null;
            if (_profileService.Profiles.Count > 1 && !NINA.Properties.Settings.Default.UseSavedProfileSelection && !_profileService.ProfileWasSpecifiedFromCommandLineArgs) {
                profileSelectionWindow = new ProfileSelectView();
                profileSelection = new ProfileSelectVM(_profileService);
                Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                profileSelectionWindow.DataContext = profileSelection;
                profileSelectionWindow.Show();
                profileSelectionWindow.Closed +=
                    (s, ev) => {
                        if (!profileSelection.ProfileIsSelected) {
                            Shutdown();
                            return;
                        }
                    };
                try {
                    profileSelection.WaitForSelection();
                } catch (Exception) {
                    Shutdown();
                    return;
                }
                profileSelectionWindow.IsEnabled = false;
                profileSelection.Wait100msNonBlocking();
            }
            CreateThemeBrushes(Current.Resources);
            _mainWindowViewModel = CompositionRoot.Compose(_profileService, _commandLineOptions);
            var mainWindow = new MainWindow();
            this.MainWindow = mainWindow;
            mainWindow.DataContext = _mainWindowViewModel;
            mainWindow.Show();
            if (profileSelectionWindow?.IsVisible == true) {
                profileSelection?.Close();
                profileSelectionWindow?.Close();
            }
            Application.Current.ShutdownMode = ShutdownMode.OnMainWindowClose;
            ProfileService.ActivateInstanceWatcher(_profileService, mainWindow);

            StartupActions();
        }

        // The theme brushes are bound, so they belong to the thread that uses them first. Plugins load on another thread
        internal static void CreateThemeBrushes(ResourceDictionary resources) {
            var brushes = resources.MergedDictionaries.First(x => x.Source?.OriginalString.EndsWith("/Brushes.xaml") == true);
            foreach (var key in brushes.Keys) {
                _ = brushes[key];
            }
        }

        private void TextBox_GotFocus(object sender, RoutedEventArgs e) {
            (sender as TextBox).SelectAll();
        }

        protected override void OnExit(ExitEventArgs e) {
            if (e?.ApplicationExitCode != STARTUP_ERROR_EXIT_CODE) {
                this.RefreshJumpList(_profileService);
            }
        }

        private static void LogResource(ResourceDictionary res, string indentation) {
            var sb = new StringBuilder();
            foreach (var key in res.Keys) {
                sb.Append(key + ";");
            }
            Logger.Error(indentation + sb.ToString());
            LogResource(res.MergedDictionaries, indentation + "==>");
        }

        private static void LogResource(Collection<ResourceDictionary> res, string indentation) {
            foreach (var dic in res) {
                LogResource(dic, indentation + "==>");
            }
        }

        private readonly DispatcherUnhandledExceptionCoordinator _dispatcherUnhandledExceptionCoordinator =
            new DispatcherUnhandledExceptionCoordinator(
                promptUser: () => MessageBox.Show(
                    Loc.Instance["LblApplicationInBreakMode"],
                    Loc.Instance["LblUnhandledException"],
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Error,
                    MessageBoxResult.No),
                shutdownApplication: ShutdownCurrentApplication,
                logErrorMessage: message => Logger.Error(message),
                logException: exception => Logger.Error(exception),
                logXamlResources: LogXamlParseResources);

        private static void LogXamlParseResources(System.Windows.Markup.XamlParseException xamlEx) {
            Logger.Error($"Faulting xaml module: {xamlEx.BaseUri}");

            if (Application.Current?.Resources != null) {
                Logger.Error("The following resources are available");
                LogResource(Application.Current.Resources, "==>");
            }
        }

        private static void ShutdownCurrentApplication() {
            var app = Current;
            var dispatcher = app?.Dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished) {
                return;
            }

            dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => app.Shutdown()));
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e) {
            Exception exception = e.ExceptionObject as Exception;
            if (exception != null) {
                Logger.Error($"An unhandled domain exception has occurred of type {exception.GetType()}. Application must terminate: {e.IsTerminating}");
                if (exception.InnerException != null) {
                    var message = $"{exception.Message}{Environment.NewLine}{exception.StackTrace}{Environment.NewLine}Inner Exception of type {exception.InnerException.GetType()}: {Environment.NewLine}{exception.InnerException}{exception.StackTrace}";
                    Logger.Error(message);
                } else {
                    Logger.Error(exception);
                }
            } else {
                Logger.Error($"An unhandled domain exception has occurred.");
            }
        }

        [SecurityCritical]
        private void Current_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e) {
            if (_dispatcherUnhandledExceptionCoordinator.Handle(e.Exception, canPrompt: Current != null)) {
                e.Handled = true;
            }
        }
    }
}