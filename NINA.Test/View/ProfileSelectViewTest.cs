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
using NINA.View;
using NUnit.Framework;
using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Threading;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class ProfileSelectViewTest {

        [Test]
        public void ClosedWindow_IsCollected() {
            using var resources = new PluginViewResources();
            var view = ShowAndClose();

            WaitForDispatcher();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            view.IsAlive.Should().BeFalse();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference ShowAndClose() {
            var view = new ProfileSelectView { ShowActivated = false, ShowInTaskbar = false };
            view.Show();
            WaitForDispatcher();
            view.Close();

            return new WeakReference(view);
        }

        private static void WaitForDispatcher() {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }
}
