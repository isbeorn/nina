#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

namespace NINA.UITest {

    [TestFixture]
    public class SimulatorCameraTest : NinaTest {

        [Test]
        public void ConnectsAndDisconnects() {
            StartNina();
            Nina.SelectTab("Main_Tab_Equipment");
            Nina.SelectTab("Equipment_Tab_Camera");
            Nina.SelectDevice("Equipment_Camera", NinaApp.SimulatorCameraId);

            Nina.Click("Equipment_Camera_Connect");
            Nina.Click("Equipment_Camera_Disconnect");
            Nina.Click("MessageBox_OK");
            Nina.Get("Equipment_Camera_Connect");

            CloseNina();
        }
    }
}
