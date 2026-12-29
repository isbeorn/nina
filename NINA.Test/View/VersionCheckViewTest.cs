#region "copyright"

/*
    Copyright (c) 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using NINA.Core.Utility;
using NINA.View;
using NUnit.Framework;
using System;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class VersionCheckViewTest {

        [Test]
        public void ClosedWindow_IsCollectedAndIgnoresANewChangelog() {
            using var resources = new PluginViewResources();
            var source = new ChangelogSource { Changelog = "<html><body>first</body></html>" };
            var view = ShowAndClose(source);

            source.Changelog = "<html><body>second</body></html>";
            WaitForDispatcher();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            view.IsAlive.Should().BeFalse();
        }

        [Test]
        public void LoadedAgain_SubscribesToTheWindowOnce() {
            using var resources = new PluginViewResources();
            var view = new VersionCheckView();
            var window = new Window { Content = view, Left = -32000, Top = -32000, ShowActivated = false, ShowInTaskbar = false };

            try {
                window.Show();
                WaitForDispatcher();

                // A theme message of Windows raises the event again
                view.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

                CountClosedHandlers(window).Should().Be(1);
            } finally {
                window.Close();
            }
        }

        [Test]
        public void LoadedWithoutWindow_SubscribesAsSoonAsThereIsOne() {
            using var resources = new PluginViewResources();
            var view = new VersionCheckView();

            view.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            var window = new Window { Content = view, Left = -32000, Top = -32000, ShowActivated = false, ShowInTaskbar = false };

            try {
                window.Show();
                WaitForDispatcher();

                CountClosedHandlers(window).Should().Be(1);
            } finally {
                window.Close();
            }
        }

        private static int CountClosedHandlers(Window window) {
            var events = (EventHandlerList)typeof(Window).GetProperty("Events", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
            object key = typeof(Window).GetField("EVENT_CLOSED", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

            return events[key]?.GetInvocationList().Length ?? 0;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference ShowAndClose(ChangelogSource source) {
            var view = new VersionCheckView { DataContext = source };
            var window = new Window { Content = view, Left = -32000, Top = -32000, ShowActivated = false, ShowInTaskbar = false };
            window.Show();
            WaitForDispatcher();
            window.Close();

            return new WeakReference(view);
        }

        private static void WaitForDispatcher() {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }

        private sealed class ChangelogSource : BaseINPC {
            private string changelog = string.Empty;

            public string Changelog {
                get => changelog;
                set {
                    changelog = value;
                    RaisePropertyChanged();
                }
            }
        }
    }
}
