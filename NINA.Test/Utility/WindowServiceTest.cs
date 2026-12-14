#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using NINA.Core.Utility.WindowService;
using NUnit.Framework;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace NINA.Test.Utility {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class WindowServiceTest {

        [Test]
        public void Show_FromBackgroundThread_DoesNotBlockWhenDispatcherIsBusy() {
            EnsureApplication();
            var sut = new TestableWindowService(Dispatcher.CurrentDispatcher);

            try {
                // Blocking synchronously on the STA dispatcher thread prevents queued dispatcher work from running.
                // A synchronous Dispatcher.Invoke inside Show would deadlock here; BeginInvoke returns immediately.
                Task backgroundShow = Task.Run(() => sut.Show("content", "Background Show", ResizeMode.NoResize, WindowStyle.ToolWindow));

                bool completedWithoutDispatcher = backgroundShow.Wait(TimeSpan.FromSeconds(5));
                completedWithoutDispatcher.Should().BeTrue();
                sut.CreatedWindow.Should().BeNull();

                PumpDispatcher();

                sut.CreatedWindow.Should().NotBeNull();
                sut.CreatedWindow.Title.Should().Be("Background Show");
            } finally {
                Task closeTask = sut.Close();
                PumpDispatcher();
                closeTask.Wait(TimeSpan.FromSeconds(5));
            }
        }

        [Test]
        public void Close_BeforeQueuedBackgroundShowRuns_SkipsOpeningWindow() {
            EnsureApplication();
            var sut = new TestableWindowService(Dispatcher.CurrentDispatcher);

            Task backgroundShow = Task.Run(() => sut.Show("content", "Skipped Show", ResizeMode.NoResize, WindowStyle.ToolWindow));
            backgroundShow.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();

            Task closeTask = sut.Close();
            PumpDispatcher();
            closeTask.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();

            sut.CreatedWindow.Should().BeNull();
        }

        [Test]
        public void ShowDialog_ClosedBeforeDispatcherExecutes_SkipsOpeningModalDialog() {
            EnsureApplication();
            var sut = new TestableWindowService(Dispatcher.CurrentDispatcher);

            IDispatcherOperationWrapper dialogOperation = sut.ShowDialog("content", "Skipped Dialog", ResizeMode.NoResize, WindowStyle.ToolWindow);
            Task closeTask = sut.Close();

            PumpDispatcher();
            dialogOperation.Task.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
            closeTask.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();

            sut.CreatedWindow.Should().BeNull();
        }

        [Test]
        public void Show_FromDispatcherThread_CreatesWindowImmediately() {
            EnsureApplication();
            var sut = new TestableWindowService(Dispatcher.CurrentDispatcher);

            try {
                sut.Show("content", "UI Thread Show", ResizeMode.NoResize, WindowStyle.ToolWindow);

                sut.CreatedWindow.Should().NotBeNull();
                sut.CreatedWindow.Title.Should().Be("UI Thread Show");
                sut.CreatedWindow.IsVisible.Should().BeTrue();
            } finally {
                Task closeTask = sut.Close();
                PumpDispatcher();
                closeTask.Wait(TimeSpan.FromSeconds(5));
            }
        }

        private static void EnsureApplication() {
            if (Application.Current == null) {
                _ = new Application {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };
            }
        }

        private static void PumpDispatcher() {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(
                DispatcherPriority.Background,
                new DispatcherOperationCallback(_ => {
                    frame.Continue = false;
                    return null;
                }),
                null);
            Dispatcher.PushFrame(frame);
        }

        private sealed class TestableWindowService : WindowService {

            public TestableWindowService(Dispatcher testDispatcher) {
                dispatcher = testDispatcher;
            }

            public CustomWindow CreatedWindow => window;
        }
    }
}
