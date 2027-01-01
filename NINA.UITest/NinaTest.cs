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
using NUnit.Framework.Interfaces;

namespace NINA.UITest {

    /// <summary>
    /// Gives each test its own run of the application
    /// </summary>
    public abstract class NinaTest {
        private NinaApp? app;

        /// <summary>
        /// The category of tests that take too long for every pull request. The workflow leaves them out.
        /// </summary>
        protected const string LocalOnly = "LocalOnly";

        internal NinaApp Nina => app ?? throw new InvalidOperationException("NINA was not started.");

        protected void StartNina(params string[] arguments) {
            app = NinaApp.Start(null, arguments);
        }

        internal void StartNina(SwitchSimulator switches, params string[] arguments) {
            app = NinaApp.Start(switches, arguments);
        }

        protected void CloseNina(string? confirmation = null) {
            Nina.Close(confirmation).Should().Be(0);
            Nina.GetLoggedErrors().Should().BeEmpty();
            Nina.CleanUp(false);
            app = null;
        }

        [TearDown]
        public void CleanUp() {
            app?.CleanUp(TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed);
            app = null;
        }
    }
}
