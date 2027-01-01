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
using MoravianCameraSDK;
using Moq;
using NINA.Core.Model.Equipment;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Model;
using NINA.Equipment.SDK.CameraSDKs.SBIGSDK;
using NINA.Equipment.SDK.CameraSDKs.SBIGSDK.SbigSharp;
using NINA.Equipment.SDK.CameraSDKs.SVBonySDK;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using System.Diagnostics;

namespace NINA.Test.Equipment.Camera {

    /// <summary>
    /// The exposure ends between two of the slow queries, which are 100 ms apart. The fastest of several runs counts,
    /// because a busy PC can delay each of them.
    /// </summary>
    [TestFixture]
    public class ExposureEndDetectionTest {
        private const int Runs = 5;
        private static readonly TimeSpan exposureTime = TimeSpan.FromMilliseconds(250);
        private static readonly TimeSpan longestDelay = TimeSpan.FromMilliseconds(30);

        [Test]
        public async Task SbigCamera_NoticesTheEndQuickly() {
            var delays = new List<TimeSpan>();

            for (int i = 0; i < Runs; i++) {
                var elapsed = new Stopwatch();
                var sdk = new Mock<ISbigSdk>();
                sdk.Setup(x => x.OpenDevice(It.IsAny<SBIG.DeviceType>())).Returns(new DeviceInfo { CameraType = SBIG.CameraType.ST_8 });
                sdk.Setup(x => x.QueryTemperatureStatus(It.IsAny<SBIG.DeviceType>())).Returns(new SBIG.QueryTemperatureStatusResults2());
                sdk.Setup(x => x.StartExposure(It.IsAny<SBIG.DeviceType>(), It.IsAny<SBIG.CCD>(), It.IsAny<NINA.Equipment.SDK.CameraSDKs.SBIGSDK.ReadoutMode>(),
                        It.IsAny<bool>(), It.IsAny<double>(), It.IsAny<System.Drawing.Point>(), It.IsAny<System.Drawing.Size>()))
                    .Callback(elapsed.Restart);
                sdk.Setup(x => x.GetExposureState(It.IsAny<SBIG.DeviceType>(), It.IsAny<SBIG.CCD>()))
                    .Returns(() => elapsed.Elapsed >= exposureTime ? CommandState.COMPLETE : CommandState.IN_PROGRESS);
                var camera = new SBIGCamera(sdk.Object, SBIG.CCD.Imaging, new DeviceQueryInfo { Name = "SBIG", SerialNumber = "1" },
                    Mock.Of<IProfileService>(), Mock.Of<IExposureDataFactory>());
                (await camera.Connect(CancellationToken.None)).Should().BeTrue();

                camera.StartExposure(CreateSequence());
                await camera.WaitUntilExposureIsReady(CancellationToken.None);
                delays.Add(elapsed.Elapsed - exposureTime);
            }

            delays.Min().Should().BeLessThan(longestDelay);
        }

        [Test]
        public async Task MoravianCamera_NoticesTheEndQuickly() {
            var delays = new List<TimeSpan>();

            for (int i = 0; i < Runs; i++) {
                var elapsed = new Stopwatch();
                var sdk = new Mock<IMoravianCameraSDK>();
                bool isConnected;
                int integerValue;
                bool ready;
                sdk.Setup(x => x.Initialize(It.IsAny<uint>())).Returns(1);
                sdk.Setup(x => x.GetBooleanParameter(It.IsAny<nuint>(), MoravianBooleanParameter.gbpConnected, out isConnected))
                    .Returns((nuint _, MoravianBooleanParameter _, out bool value) => value = true);
                sdk.Setup(x => x.GetIntegerParameter(It.IsAny<nuint>(), It.IsAny<MoravianIntegerParameter>(), out integerValue))
                    .Returns((nuint _, MoravianIntegerParameter _, out int value) => {
                        value = 1;
                        return true;
                    });
                sdk.As<IMoravianCameraTimingExposure>()
                    .Setup(x => x.StartExposure(It.IsAny<nuint>(), It.IsAny<double>(), It.IsAny<bool>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>()))
                    .Returns(true)
                    .Callback(elapsed.Restart);
                sdk.As<IMoravianCameraTimingExposure>()
                    .Setup(x => x.ImageReady(It.IsAny<nuint>(), out ready))
                    .Returns((nuint _, out bool isReady) => isReady = elapsed.Elapsed >= exposureTime);
                var camera = new MoravianCamera(1, "1", "Moravian", "Moravian", "", "", "", sdk.Object, Mock.Of<IProfileService>(), Mock.Of<IExposureDataFactory>());
                (await camera.Connect(CancellationToken.None)).Should().BeTrue();

                camera.StartExposure(CreateSequence());
                await camera.WaitUntilExposureIsReady(CancellationToken.None);
                delays.Add(elapsed.Elapsed - exposureTime);
            }

            delays.Min().Should().BeLessThan(longestDelay);
        }

        [Test]
        public async Task SVBonySdk_AsksForTheImageRightAfterTheExposure() {
            var delays = new List<TimeSpan>();

            for (int i = 0; i < Runs; i++) {
                var elapsed = new Stopwatch();
                var pinvoke = new Mock<ISVBonyPInvokeProxy>();
                pinvoke.Setup(x => x.SVBSendSoftTrigger(It.IsAny<int>())).Callback(elapsed.Restart);
                pinvoke.Setup(x => x.SVBGetVideoDataMono16(It.IsAny<int>(), It.IsAny<ushort[]>(), It.IsAny<int>(), It.IsAny<int>())).Callback(elapsed.Stop);
                var sdk = new SVBonySDK(1, pinvoke.Object);
                sdk.Connect();

                sdk.StartExposure(exposureTime.TotalSeconds, 10, 10);
                await sdk.GetExposure(exposureTime.TotalSeconds, 10, 10, CancellationToken.None);
                delays.Add(elapsed.Elapsed - exposureTime);
            }

            delays.Min().Should().BeLessThan(longestDelay);
        }

        private static CaptureSequence CreateSequence() {
            return new CaptureSequence(exposureTime.TotalSeconds, CaptureSequence.ImageTypes.LIGHT, null, new BinningMode(1, 1), 1);
        }
    }
}
