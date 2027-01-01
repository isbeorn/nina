#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using NINA.View;
using NUnit.Framework;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class OverViewAutoHideWindowTest {

        [Test]
        public void Unloaded_OnlyTheCurrentWindowStaysRegistered() {
            using var resources = new PluginViewResources();
            var view = new OverView { DataContext = new { LoadAvalonDockLayoutCommand = new { Execution = new { IsCompleted = true } } } };
            var window = new Window { Content = view, Width = 300, Height = 200, Left = -32000, Top = -32000, ShowActivated = false, ShowInTaskbar = false };

            try {
                window.Show();
                WaitForDispatcher();
                var previousWindow = view.dockManager.AutoHideWindow;

                // A theme message of Windows raises both events while the dock stays in the window
                view.dockManager.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
                view.dockManager.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                WaitForDispatcher();

                view.dockManager.AutoHideWindow.Should().NotBeSameAs(previousWindow);
                ((HwndSource)PresentationSource.FromVisual(view)).ChildKeyboardInputSinks.Should().Equal(view.dockManager.AutoHideWindow);
            } finally {
                window.Close();
            }
        }

        [Test]
        public void Unloaded_WithoutOwnLayout_DoesNotFail() {
            using var resources = new PluginViewResources();
            var view = new OverView();

            // AvalonDock replaces a missing layout and a missing root panel
            view.dockManager.Layout = null;
            view.dockManager.Layout.RootPanel = null;
            Action unload = () => view.dockManager.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));

            view.dockManager.Layout.RootPanel.Should().NotBeNull();
            unload.Should().NotThrow();
        }

        private static void WaitForDispatcher() {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }
}
