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
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    [CancelAfter(60000)]
    public class TabControlTemplateTest {
        private PluginViewResources resources = null!;
        private Window host = null!;

        [SetUp]
        public void SetUp() {
            resources = new PluginViewResources();
        }

        [TearDown]
        public void TearDown() {
            host?.Close();
            resources.Dispose();
        }

        [TestCase(Dock.Left, false)]
        [TestCase(Dock.Top, false)]
        [TestCase(Dock.Right, false)]
        [TestCase(Dock.Left, true)]
        public void SelectedContent_IsInTheAutomationTree(Dock placement, bool secondLevel) {
            TabControl tabControl = Show(placement, secondLevel);

            tabControl.SelectedIndex = 1;
            Pump();

            Ids(UIElementAutomationPeer.CreatePeerForElement(tabControl)).Should().Contain("Box1").And.NotContain("Box0");
        }

        [TestCase(Dock.Left, false)]
        [TestCase(Dock.Top, false)]
        [TestCase(Dock.Right, false)]
        [TestCase(Dock.Left, true)]
        public void SelectingATab_DoesNotFocusItsContent(Dock placement, bool secondLevel) {
            TabControl tabControl = Show(placement, secondLevel);
            TabItem[] tabs = tabControl.Items.Cast<TabItem>().ToArray();

            Box(tabs[0]).Focus().Should().BeTrue();
            Click(tabs[1]);

            tabControl.SelectedIndex.Should().Be(1);
            Keyboard.FocusedElement.Should().BeSameAs(tabs[1]);

            Box(tabs[1]).Focus().Should().BeTrue();
            tabControl.SelectedIndex = 2;
            Pump();

            Keyboard.FocusedElement.Should().BeSameAs(tabs[2]);

            Keyboard.ClearFocus();
            Click(tabs[0]);

            Keyboard.FocusedElement.Should().BeSameAs(tabs[0]);

            // The Tab key and code still reach the content afterwards
            Box(tabs[0]).Focus().Should().BeTrue();
        }

        // The same path as a click with the mouse
        private static void Click(TabItem tab) {
            tab.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) {
                RoutedEvent = UIElement.MouseLeftButtonDownEvent
            });
            Pump();
        }

        private TabControl Show(Dock placement, bool secondLevel) {
            TabControl tabControl = new TabControl { TabStripPlacement = placement };

            if (secondLevel) {
                tabControl.Style = (Style)Application.Current.FindResource("SecondLevelTabControl");
            }

            for (int i = 0; i < 3; i++) {
                StackPanel content = new StackPanel();
                content.Children.Add(new ComboBox());
                TextBox box = new TextBox();
                System.Windows.Automation.AutomationProperties.SetAutomationId(box, $"Box{i}");
                content.Children.Add(box);
                tabControl.Items.Add(new TabItem { Header = $"Tab {i}", Content = content });
            }

            host = new Window {
                Width = 800,
                Height = 600,
                Left = -20000,
                Top = -20000,
                WindowStartupLocation = WindowStartupLocation.Manual,
                ShowInTaskbar = false,
                ShowActivated = false,
                Content = tabControl
            };
            host.Show();
            Pump();

            return tabControl;
        }

        private static TextBox Box(TabItem tab) {
            return (TextBox)((StackPanel)tab.Content).Children[1];
        }

        private static IEnumerable<string> Ids(AutomationPeer peer) {
            return new[] { peer.GetAutomationId() }.Concat((peer.GetChildren() ?? []).SelectMany(Ids));
        }

        private static void Pump() {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }
}
