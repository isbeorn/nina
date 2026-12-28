#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

namespace NINA.UITest {

    [TestFixture]
    public class NavigationTest : NinaTest {

        [Test]
        public void EveryTabOpensWithoutAnError() {
            StartNina();

            string[] tabs = [
                "Main_Tab_Equipment", "Equipment_Tab_Camera", "Equipment_Tab_FilterWheel", "Equipment_Tab_Focuser", "Equipment_Tab_Rotator",
                "Equipment_Tab_Telescope", "Equipment_Tab_Guider", "Equipment_Tab_Switch", "Equipment_Tab_FlatDevice", "Equipment_Tab_Weather",
                "Equipment_Tab_Dome", "Equipment_Tab_SafetyMonitor",
                "Main_Tab_SkyAtlas", "Main_Tab_Framing", "Main_Tab_FlatWizard",
                "Main_Tab_Sequencer", "Main_Tab_Imaging",
                "Main_Tab_Options", "Options_Tab_General", "Options_Tab_Equipment", "Options_Tab_AutoFocus", "Options_Tab_Dome",
                "Options_Tab_Imaging", "Options_Tab_PlateSolving",
                "Main_Tab_Plugins", "Plugins_Tab_Installed", "Plugins_Tab_Available"
            ];

            foreach (string tab in tabs) {
                Nina.SelectTab(tab);
            }

            CloseNina();
        }
    }
}
