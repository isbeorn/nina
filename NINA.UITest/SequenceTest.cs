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
using System.Text;

namespace NINA.UITest {

    [TestFixture]
    public class SequenceTest : NinaTest {

        [Test]
        public void SavesEveryExposureOfASequence() {
            StartNina("--sequencefile", Path.Combine(AppContext.BaseDirectory, "Assets", "simulator-sequence.json"));
            Nina.SelectTab("Main_Tab_Equipment");
            Nina.SelectTab("Equipment_Tab_Camera");
            Nina.SelectDevice("Equipment_Camera", NinaApp.SimulatorCameraId);
            Nina.Click("Equipment_Camera_Connect");
            Nina.Get("Equipment_Camera_Disconnect");

            Nina.SelectTab("Main_Tab_Sequencer");
            Nina.Click("Sequencer_Navigation_Advanced");
            Nina.Click("Sequencer_Advanced_Start");

            // Files get their final name when they are complete
            NinaApp.WaitUntil(() => GetImages().Length == 3, "three saved images", TimeSpan.FromSeconds(60));
            Nina.Get("Sequencer_Advanced_Start");

            foreach (string image in GetImages()) {
                byte[] content = File.ReadAllBytes(image);
                Encoding.ASCII.GetString(content, 0, 30).Should().Be("SIMPLE  =                    T");
                (content.Length % 2880).Should().Be(0, "a FITS file consists of complete blocks");
            }

            // The progress of the loop counts as a change of the sequence
            CloseNina("MessageBox_Yes");
        }

        private string[] GetImages() {
            return Directory.GetFiles(Nina.ImageDirectory, "*.fits", SearchOption.AllDirectories);
        }
    }
}
