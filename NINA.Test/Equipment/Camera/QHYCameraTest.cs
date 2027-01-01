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
using NINA.Equipment.Equipment.MyCamera;
using NINA.Profile.Interfaces;
using QHYCCD;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace NINA.Test.Equipment.Camera {

    [TestFixture]
    public class QHYCameraTest {

        [Test]
        public void FailedConnect_ClosesTheCameraAndEndsTheCoolerWorker() {
            var sdk = new Mock<IQhySdk>();
            sdk.Setup(x => x.IsControl(It.IsIn(QhySdk.CONTROL_ID.CONTROL_COOLER, QhySdk.CONTROL_ID.CONTROL_USBTRAFFIC))).Returns(true);
            sdk.Setup(x => x.GetParamMinMaxStep(QhySdk.CONTROL_ID.CONTROL_USBTRAFFIC, ref It.Ref<double>.IsAny, ref It.Ref<double>.IsAny, ref It.Ref<double>.IsAny))
                .Returns(QhySdk.QHYCCD_ERROR);
            // The constructor needs a connected camera
            var camera = (QHYCamera)RuntimeHelpers.GetUninitializedObject(typeof(QHYCamera));
            camera.Sdk = sdk.Object;
            GetField("profileService").SetValue(camera, new Mock<IProfileService> { DefaultValue = DefaultValue.Mock }.Object);

            camera.ConnectSync().Should().BeFalse();

            sdk.Verify(x => x.Open(It.IsAny<string>()), Times.Once);
            sdk.Verify(x => x.Close(), Times.Once);
            GetField("coolerTask").GetValue(camera).Should().BeNull();
            camera.Connected.Should().BeFalse();
        }

        private static FieldInfo GetField(string name) {
            return typeof(QHYCamera).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
        }
    }
}
