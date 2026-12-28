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
using NINA.Core.Utility.Notification;

namespace NINA.Test.Utility {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class NotificationHostWindowTest {

        [Test]
        public void Show_DoesNotTakeTheFocusFromTheWindowTheUserTypesIn() {
            NotificationHostWindow window = new NotificationHostWindow();
            bool activated = false;
            window.Activated += (_, _) => activated = true;

            try {
                window.ShowIfNeeded();
                window.IsVisible.Should().BeTrue();

                window.HideIfPossible();
                window.ShowIfNeeded();
                window.IsVisible.Should().BeTrue();
            } finally {
                window.Close();
            }

            activated.Should().BeFalse();
        }
    }
}
