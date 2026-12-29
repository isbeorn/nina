#region "copyright"

/*
    Copyright (c) 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using AvalonDock;
using AvalonDock.Layout;
using FluentAssertions;
using NINA.View;
using NUnit.Framework;
using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class OverViewTest {

        [Test]
        public void ReleasePanels_PanelsOfThePreviousLoadAreUnsubscribed() {
            var pane = new LayoutAnchorablePane(new LayoutAnchorable { Title = "Panel" });
            var root = new LayoutPanel(pane);
            var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = root } };
            var window = new Window { Content = manager, Width = 300, Height = 200, Left = -32000, Top = -32000, ShowActivated = false, ShowInTaskbar = false };

            try {
                window.Show();
                WaitForDispatcher();
                int propertyHandlers = CountHandlers(pane, "PropertyChanged");
                int treeHandlers = CountHandlers(root, "ChildrenTreeChanged");

                window.Content = null;
                WaitForDispatcher();
                OverView.ReleasePanels(root);
                window.Content = manager;
                WaitForDispatcher();

                manager.LayoutRootPanel.Should().NotBeNull();
                propertyHandlers.Should().BePositive();
                treeHandlers.Should().BePositive();
                CountHandlers(pane, "PropertyChanged").Should().Be(propertyHandlers);
                CountHandlers(root, "ChildrenTreeChanged").Should().Be(treeHandlers);
            } finally {
                window.Close();
            }
        }

        [Test]
        public void ReleaseSides_TabsOfThePreviousLoadAreUnsubscribed() {
            var panel = new LayoutAnchorable { Title = "Panel" };
            var root = new LayoutPanel(new LayoutAnchorablePane(panel));
            var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = root } };
            var window = new Window { Content = manager, Width = 300, Height = 200, Left = -32000, Top = -32000, ShowActivated = false, ShowInTaskbar = false };

            try {
                window.Show();
                panel.ToggleAutoHide();
                WaitForDispatcher();
                var group = (LayoutAnchorGroup)panel.Parent;
                int activeHandlers = CountHandlers(panel, "IsActiveChanged");
                int selectedHandlers = CountHandlers(panel, "IsSelectedChanged");
                int childrenHandlers = CountHandlers(group.Children, "CollectionChanged");

                window.Content = null;
                WaitForDispatcher();
                OverView.ReleaseSides(manager.Layout);
                window.Content = manager;
                WaitForDispatcher();

                activeHandlers.Should().BePositive();
                CountHandlers(panel, "IsActiveChanged").Should().Be(activeHandlers);
                CountHandlers(panel, "IsSelectedChanged").Should().Be(selectedHandlers);
                CountHandlers(group.Children, "CollectionChanged").Should().Be(childrenHandlers);

                panel.ToggleAutoHide();
                panel.IsAutoHidden.Should().BeFalse();
            } finally {
                window.Close();
            }
        }

        private static int CountHandlers(object source, string eventName) {
            FieldInfo field = null;
            for (Type type = source.GetType(); field == null; type = type.BaseType) {
                field = type.GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            }

            return ((Delegate)field.GetValue(source))?.GetInvocationList().Length ?? 0;
        }

        private static void WaitForDispatcher() {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }
}
