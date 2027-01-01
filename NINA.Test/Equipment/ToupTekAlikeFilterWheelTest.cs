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
using NINA.Equipment.Equipment.MyFilterWheel;
using NINA.Equipment.Interfaces;
using NINA.Profile.Interfaces;

namespace NINA.Test.Equipment {

    [TestFixture]
    public class ToupTekAlikeFilterWheelTest {

        [Test]
        public async Task Connect_CanceledDuringCalibration_ClosesTheDevice() {
            var sdk = new Mock<IToupTekAlikeCameraSDK>();
            sdk.Setup(x => x.Open(It.IsAny<string>())).Returns(sdk.Object);
            var sut = new ToupTekAlikeFilterWheel(new ToupTekAlikeDeviceInfo { id = "wheel" }, sdk.Object, Mock.Of<IProfileService>());

            (await sut.Connect(new CancellationToken(true))).Should().BeFalse();

            sdk.Verify(x => x.Open("wheel"), Times.Once);
            sdk.Verify(x => x.Close(), Times.Once);
        }
    }
}
