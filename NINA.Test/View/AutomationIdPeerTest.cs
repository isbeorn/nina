#region "copyright"

/*
    Copyright (c) 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using NINA.Core.MyMessageBox;
using NINA.View;
using NINA.View.Equipment;
using NINA.View.Sequencer.AdvancedSequencer;
using System.Collections.Generic;
using System.Dynamic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    [CancelAfter(60000)]
    public class AutomationIdPeerTest {
        private PluginViewResources resources = null!;

        [SetUp]
        public void SetUp() {
            // Replaces IProfileService with a mock, so that no view can load or save a profile of the user
            resources = new PluginViewResources();

            string[] sources = [
                "/NINA.WPF.Base;component/Resources/Styles/DataGrid.xaml",
                "/NINA.WPF.Base;component/Resources/Styles/RepeatButton.xaml",
                "/NINA.WPF.Base;component/Resources/Styles/ToggleButton.xaml",
                "/NINA.WPF.Base;component/Resources/Styles/Slider.xaml",
                "/NINA.WPF.Base;component/Resources/Styles/Expander.xaml",
                "/NINA.WPF.Base;component/Resources/Styles/CancellableButton.xaml",
                "/NINA.WPF.Base;component/Resources/Styles/DatePicker.xaml",
                "/NINA.WPF.Base;component/Resources/Styles/StepperControl.xaml",
                "/NINA.WPF.Base;component/Resources/Styles/ContextMenu.xaml",
                "/NINA.WPF.Base;component/Resources/Styles/SplitButton.xaml",
                "/NINA.WPF.Base;component/Resources/Styles/ColorPicker.xaml",
                "/NINA;component/Resources/Styles/Window.xaml",
                "/NINA;component/Resources/Styles/AvalonDock.xaml",
                "/NINA;component/Resources/Styles/Oxyplot.xaml"
            ];

            foreach (string source in sources) {
                Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(source, UriKind.Relative) });
            }
        }

        [TearDown]
        public void TearDown() {
            resources.Dispose();
        }

        [Test]
        public void MainWindow_ExposesShellIds() {
            MainWindow window = new MainWindow();
            window.ApplyTemplate();
            FrameworkElement content = (FrameworkElement)window.Content;
            window.Content = null;

            VisualIds(window).Should().Contain(["Main_Window_Minimize", "Main_Window_Maximize", "Main_Window_Close"]);
            PeerIds(content).Should().Contain([
                "Main_Tab_Equipment",
                "Main_Tab_Sequencer",
                "Main_Tab_Imaging",
                "Main_StatusBar_About"
            ]);
        }

        [Test]
        public void MainWindow_ExposesContentOfTheSelectedTabs() {
            MainWindow window = new MainWindow();
            FrameworkElement content = (FrameworkElement)window.Content;
            window.Content = null;

            // Selects the equipment tab, whose content is otherwise not created
            dynamic application = new ExpandoObject();
            application.TabIndex = 0;
            content.DataContext = new { AppVM = (object)application };

            PeerIds(content).Should().Contain([
                "Equipment_Tab_Camera",
                "Equipment_Camera_DeviceList",
                "Equipment_Camera_Connect",
                "Equipment_Camera_Disconnect"
            ]);
        }

        [Test]
        public void CameraView_DerivesConnectorIds() {
            PeerIds(new CameraView()).Should().Contain([
                "Equipment_Camera",
                "Equipment_Camera_DeviceList",
                "Equipment_Camera_Setup",
                "Equipment_Camera_Refresh",
                "Equipment_Camera_Connect",
                "Equipment_Camera_Disconnect"
            ]);
        }

        [Test]
        public void AdvancedSequencer_ExposesToolbarIds() {
            string[] sources = [
                "/NINA.Sequencer;component/Resources/Styles/ProgressStyle.xaml",
                "/NINA.Sequencer;component/Resources/Styles/SequenceContainerStyles.xaml",
                "/NINA.Sequencer;component/SequenceItem/Expressions/DataTemplates.xaml"
            ];

            foreach (string source in sources) {
                Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(source, UriKind.Relative) });
            }

            PeerIds(new AdvancedSequencerView()).Should().Contain([
                "Sequencer_Advanced_Load",
                "Sequencer_Advanced_Save",
                "Sequencer_Advanced_Start",
                "Sequencer_Advanced_Stop"
            ]);
        }

        [Test]
        public void ImagingViews_ExposeSnapshotAndImageIds() {
            PeerIds(new AnchorableCameraControlView()).Should().Contain([
                "Imaging_Snapshot_ExposureTime",
                "Imaging_Snapshot_Binning",
                "Imaging_Snapshot_Loop",
                "Imaging_Snapshot_Start"
            ]);
            PeerIds(new ImageControlView()).Should().Contain([
                "Imaging_Image",
                "Imaging_Image_ZoomIn",
                "Imaging_Image_ZoomOneToOne",
                "Imaging_Image_AutoStretch",
                "Imaging_Image_StarDetection",
                "Imaging_Image_Crosshair"
            ]);
        }

        [Test]
        public void DockToggles_UseTheContentId() {
            OverView view = new OverView {
                DataContext = new {
                    LoadAvalonDockLayoutCommand = new { Execution = new { IsCompleted = true } },
                    AnchorableTools = new[] { new { ContentId = "ImagingVM", IsVisible = true } },
                    AnchorableInfoPanels = new[] { new { ContentId = "CameraVM", IsVisible = true } }
                }
            };

            PeerIds(view).Should().Contain(["Imaging_Tool_ImagingVM", "Imaging_InfoPanel_CameraVM", "Imaging_Layout_Lock"]);
        }

        [Test]
        public void Dialogs_ExposeAnswerIds() {
            MyMessageBoxView messageBox = new MyMessageBoxView();
            FrameworkElement content = (FrameworkElement)messageBox.Content;
            messageBox.Content = null;

            PeerIds(content).Should().Contain(["MessageBox_Cancel", "MessageBox_No", "MessageBox_OK", "MessageBox_Yes"]);

            // A window that stays open is listed in Application.Windows for the following tests
            messageBox.Close();
        }

        private static HashSet<string> PeerIds(FrameworkElement view) {
            Window host = new Window {
                Width = 1600,
                Height = 1000,
                Left = -20000,
                Top = -20000,
                WindowStartupLocation = WindowStartupLocation.Manual,
                ShowInTaskbar = false,
                ShowActivated = false,
                Content = view
            };

            try {
                host.Show();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                host.UpdateLayout();

                HashSet<string> ids = new HashSet<string>();
                Collect(UIElementAutomationPeer.CreatePeerForElement(host), ids);
                return ids;
            } finally {
                host.Content = null;
                host.Close();
            }
        }

        private static void Collect(AutomationPeer peer, HashSet<string> ids) {
            string id = peer.GetAutomationId();
            if (!string.IsNullOrEmpty(id)) {
                ids.Add(id);
            }

            foreach (AutomationPeer child in peer.GetChildren() ?? []) {
                Collect(child, ids);
            }
        }

        private static IEnumerable<string> VisualIds(DependencyObject root) {
            return Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(root))
                .Select(index => VisualTreeHelper.GetChild(root, index))
                .SelectMany(child => (child is Button button
                    ? new[] { UIElementAutomationPeer.CreatePeerForElement(button).GetAutomationId() }
                    : []).Concat(VisualIds(child)));
        }
    }
}
