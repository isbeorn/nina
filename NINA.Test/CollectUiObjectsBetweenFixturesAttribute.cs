#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Test;
using NUnit.Framework.Interfaces;

[assembly: CollectUiObjectsBetweenFixtures]

namespace NINA.Test {

    /// <summary>
    /// Collects the closed views of a UI fixture before the next fixture starts. Until then their resources follow every
    /// profile and color schema change, which slows down all later UI tests.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class CollectUiObjectsBetweenFixturesAttribute : Attribute, ITestAction {
        private string? uiFixture;

        public ActionTargets Targets => ActionTargets.Test;

        public void BeforeTest(ITest test) {
            if (uiFixture != null && uiFixture != test.ClassName) {
                uiFixture = null;
                GC.Collect();
            }
        }

        public void AfterTest(ITest test) {
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA) {
                uiFixture = test.ClassName;
            }
        }
    }
}
