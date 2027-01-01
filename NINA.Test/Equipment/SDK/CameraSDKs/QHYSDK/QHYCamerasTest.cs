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
using Moq;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using QHYCCD;

namespace NINA.Test.Equipment.SDK.CameraSDKs.QHYSDK {

    [TestFixture]
    public class QHYCamerasTest {

        [TestCase(0u, 0u)]
        [TestCase(1u, 1u)]
        [TestCase(1u, 2u)]
        public void GetCamera_IndexIsNotBelowTheCount_Throws(uint count, uint cameraId) {
            var sdk = new Mock<IQhySdk>();
            sdk.Setup(x => x.Scan()).Returns(count);
            var cameras = new QHYCameras(Mock.Of<IExposureDataFactory>()) { Sdk = sdk.Object };

            Action act = () => cameras.GetCamera(cameraId, Mock.Of<IProfileService>());

            act.Should().Throw<IndexOutOfRangeException>();
        }
    }
}
