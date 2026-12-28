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
using Moq;
using NINA.Image.ImageData;
using NINA.Profile.Interfaces;
using NUnit.Framework;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NINA.Test.Image.RawConverter {

    [TestFixture]
    public class RawDataOwnershipTest {

        // A camera plugin may fill the same array again for its next frame while this one still waits to be saved
        [Test]
        public async Task RAWData_DoesNotChangeWhenTheArrayGivenToThePublicFactoryIsReused() {
            var utility = new ImageDataFactoryTestUtility();
            utility.ProfileServiceMock.SetupGet(x => x.ActiveProfile.CameraSettings.BitScaling).Returns(false);
            var buffer = TestDng.CreateCanon();
            var content = buffer.ToArray();

            var exposure = utility.ExposureDataFactory.CreateRAWExposureData(buffer, "dng", 16, new ImageMetaData());
            var image = await exposure.ToImageData();
            Array.Clear(buffer);

            image.Data.FlatArray.Should().HaveCount(TestDng.Width * TestDng.Height);
            image.Data.RAWData.Should().Equal(content);
        }

        [Test]
        public async Task RAWData_IsTheArrayOfADriverThatHandsItOver() {
            var utility = new ImageDataFactoryTestUtility();
            utility.ProfileServiceMock.SetupGet(x => x.ActiveProfile.CameraSettings.BitScaling).Returns(false);
            var buffer = TestDng.CreateCanon();

            var exposure = utility.ExposureDataFactory.CreateRAWExposureData(buffer, "dng", 16, new ImageMetaData());
            exposure.OwnsRawBytes = true;
            var image = await exposure.ToImageData();

            image.Data.FlatArray.Should().HaveCount(TestDng.Width * TestDng.Height);
            image.Data.RAWData.Should().BeSameAs(buffer);
        }
    }
}
