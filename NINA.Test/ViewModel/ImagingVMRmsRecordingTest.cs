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
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyFilterWheel;
using NINA.Equipment.Equipment.MyFocuser;
using NINA.Equipment.Equipment.MyRotator;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Equipment.MyWeatherData;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Equipment.Model;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.ViewModel;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;

namespace NINA.Test.ViewModel {

    [TestFixture]
    public class ImagingVMRmsRecordingTest {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        private Mock<ICameraMediator> cameraMediator;
        private Mock<IGuiderMediator> guiderMediator;
        private Mock<IImageControlVM> imageControl;
        private Mock<IApplicationStatusMediator> statusMediator;
        private ImagingVM sut;

        [SetUp]
        public void SetUp() {
            cameraMediator = new Mock<ICameraMediator>();
            guiderMediator = new Mock<IGuiderMediator>();
            imageControl = new Mock<IImageControlVM>();
            statusMediator = new Mock<IApplicationStatusMediator>();
            sut = new ImagingVM(
                Mock.Of<IProfileService>(x => x.ActiveProfile == new NINA.Profile.Profile()),
                Mock.Of<IImagingMediator>(),
                cameraMediator.Object,
                Mock.Of<ITelescopeMediator>(),
                Mock.Of<IFilterWheelMediator>(),
                Mock.Of<IFocuserMediator>(),
                Mock.Of<IRotatorMediator>(),
                guiderMediator.Object,
                Mock.Of<IWeatherDataMediator>(),
                statusMediator.Object,
                imageControl.Object,
                Mock.Of<IImageStatisticsVM>(x => x.UpdateStatistics(It.IsAny<IImageData>()) == Task.CompletedTask),
                Mock.Of<IImageHistoryVM>());
            sut.UpdateDeviceInfo(new CameraInfo { Connected = true });
            sut.UpdateDeviceInfo(new TelescopeInfo());
            sut.UpdateDeviceInfo(new FilterWheelInfo());
            sut.UpdateDeviceInfo(new FocuserInfo());
            sut.UpdateDeviceInfo(new RotatorInfo());
            sut.UpdateDeviceInfo(new WeatherDataInfo());
        }

        [TearDown]
        public void TearDown() {
            sut.Dispose();
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task CaptureImage_ExposureDoesNotFinish_StopsRmsRecording(bool cancelled) {
            Guid recording = Guid.NewGuid();
            Exception failure = cancelled ? new OperationCanceledException() : new InvalidOperationException("Exposure failed");
            guiderMediator.Setup(x => x.StartRMSRecording()).Returns(recording);
            cameraMediator
                .Setup(x => x.Capture(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>()))
                .ThrowsAsync(failure);

            Func<Task> capture = () => sut.CaptureImage(CreateSequence(), CancellationToken.None, null).WaitAsync(Timeout);

            (await capture.Should().ThrowAsync<Exception>()).Which.Should().BeSameAs(failure);
            guiderMediator.Verify(x => x.StopRMSRecording(recording), Times.Once);
        }

        [Test]
        public async Task CaptureImage_ExposureFinishes_StopsRmsRecordingBeforeDownload() {
            Guid recording = Guid.NewGuid();
            var rms = new RMS();
            var calls = new List<string>();
            IImageData imageData = Mock.Of<IImageData>();
            SetupCapture(imageData);
            guiderMediator.Setup(x => x.StartRMSRecording()).Returns(recording).Callback(() => calls.Add("start"));
            guiderMediator.Setup(x => x.StopRMSRecording(recording)).Returns(rms).Callback(() => calls.Add("stop"));
            cameraMediator
                .Setup(x => x.Capture(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>()))
                .Returns(Task.CompletedTask)
                .Callback(() => calls.Add("capture"));

            IExposureData exposure = await sut.CaptureImage(CreateSequence(), CancellationToken.None, null).WaitAsync(Timeout);

            calls.Should().Equal("start", "capture", "stop");
            exposure.MetaData.Image.RecordedRMS.Should().BeSameAs(rms);
        }

        private void SetupCapture(IImageData data) {
            cameraMediator
                .Setup(x => x.Download(It.IsAny<CancellationToken>()))
                .ReturnsAsync(Mock.Of<IExposureData>(x => x.MetaData == new ImageMetaData()
                    && x.ToImageData(It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<CancellationToken>()) == Task.FromResult(data)));
        }

        private static CaptureSequence CreateSequence() {
            return new CaptureSequence(1, CaptureSequence.ImageTypes.SNAPSHOT, null, new BinningMode(1, 1), 1);
        }
    }
}
