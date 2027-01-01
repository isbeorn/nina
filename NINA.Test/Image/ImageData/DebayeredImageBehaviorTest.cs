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
using NINA.Core.Enum;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NUnit.Framework;

namespace NINA.Test.Image.ImageData {

    [TestFixture]
    public class DebayeredImageBehaviorTest {

        [Test]
        public void ReRender_PreservesBayerPatternAndChannelData() {
            var utility = new global::NINA.Test.ImageDataFactoryTestUtility();
            ushort[] pixels = {
                100, 2000, 300, 4000,
                5000, 600, 7000, 800,
                900, 10000, 1100, 12000,
                13000, 1400, 15000, 1600
            };
            var imageData = utility.ImageDataFactory.CreateBaseImageData(
                input: pixels,
                width: 4,
                height: 4,
                bitDepth: 16,
                isBayered: true,
                metaData: new ImageMetaData());

            var original = imageData.RenderImage().Debayer(
                saveColorChannels: true,
                saveLumChannel: true,
                bayerPattern: SensorType.GBRG);

            var reRendered = original.ReRender();

            reRendered.Should().BeAssignableTo<IDebayeredImage>();
            var reRenderedDebayered = (IDebayeredImage)reRendered;
            reRenderedDebayered.BayerPattern.Should().Be(SensorType.GBRG);
            reRenderedDebayered.SaveColorChannels.Should().BeTrue();
            reRenderedDebayered.SaveLumChannel.Should().BeTrue();
            reRenderedDebayered.DebayeredData.Red.Should().Equal(original.DebayeredData.Red);
            reRenderedDebayered.DebayeredData.Green.Should().Equal(original.DebayeredData.Green);
            reRenderedDebayered.DebayeredData.Blue.Should().Equal(original.DebayeredData.Blue);
            reRenderedDebayered.DebayeredData.Lum.Should().Equal(original.DebayeredData.Lum);
        }
    }
}
