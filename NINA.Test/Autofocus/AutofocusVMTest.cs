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
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyFocuser;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.ViewModel.AutoFocus;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;

namespace NINA.Test.Autofocus {

    [TestFixture]
    public class AutofocusVMTest {
        private Mock<IProfileService> profileServiceMock;
        private Mock<ICameraMediator> cameraMediatorMock;
        private Mock<IFilterWheelMediator> fwMediatorMock;
        private Mock<IFocuserMediator> focuserMediatorMock;
        private Mock<IGuiderMediator> guiderMediatorMock;
        private Mock<IImagingMediator> imagingMediatorMock;
        private IExposureData focusedExposure;
        private IExposureData oneStepExposure;
        private IExposureData twoStepExposure;
        private IExposureData threeStepExposure;
        private IExposureData starlessExposure;
        private ImageDataFactoryTestUtility dataFactoryUtility;
        private readonly Dictionary<IImageData, double> measurements = new Dictionary<IImageData, double>();

        [OneTimeSetUp]
        public void OneTimeSetUp() {
            dataFactoryUtility = new ImageDataFactoryTestUtility();
            profileServiceMock = dataFactoryUtility.ProfileServiceMock;
            cameraMediatorMock = new Mock<ICameraMediator>();
            fwMediatorMock = new Mock<IFilterWheelMediator>();
            focuserMediatorMock = new Mock<IFocuserMediator>();
            guiderMediatorMock = new Mock<IGuiderMediator>();
            imagingMediatorMock = new Mock<IImagingMediator>();

            // HFR follows sqrt(1 + ((position - 5000) / 100)^2).
            focusedExposure = CreateExposure(1);
            oneStepExposure = CreateExposure(Math.Sqrt(2));
            twoStepExposure = CreateExposure(Math.Sqrt(5));
            threeStepExposure = CreateExposure(Math.Sqrt(10));
            starlessExposure = CreateExposure(new StarDetectionResult().AverageHFR);
        }

        [SetUp]
        public void Setup() {
            profileServiceMock.Reset();
            cameraMediatorMock.Reset();
            fwMediatorMock.Reset();
            focuserMediatorMock.Reset();
            guiderMediatorMock.Reset();
            imagingMediatorMock.Reset();
            imagingMediatorMock
                .Setup(x => x.PrepareImage(It.IsAny<IImageData>(), It.IsAny<PrepareImageParameters>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((IImageData imageData, PrepareImageParameters _, CancellationToken _) => imageData.RenderImage());
            dataFactoryUtility.StarDetectionMock.Invocations.Clear();
            dataFactoryUtility.StarDetectionMock
                .Setup(x => x.Detect(
                    It.IsAny<IRenderedImage>(),
                    It.IsAny<PixelFormat>(),
                    It.IsAny<StarDetectionParams>(),
                    It.IsAny<IProgress<ApplicationStatus>>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync((IRenderedImage image, PixelFormat _, StarDetectionParams _, IProgress<ApplicationStatus> _, CancellationToken _) => new StarDetectionResult {
                    AverageHFR = measurements[image.RawImageData],
                    HFRStdDev = 0.1
                });
        }

        [Test]
        public async Task StartAutofocus_Trendlines_IdealRun_FiveMeasurePoints_FocusStillAtInitialPosition() {
            var ct = new CancellationToken();

            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusMethod).Returns(AFMethodEnum.STARHFR);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusCurveFitting).Returns(AFCurveFittingEnum.TRENDLINES);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusNumberOfFramesPerPoint).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusInnerCropRatio).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusOuterCropRatio).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusInitialOffsetSteps).Returns(2);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusStepSize).Returns(100);

            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.StarSensitivity).Returns(StarSensitivityEnum.Normal);
            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.NoiseReduction).Returns(NoiseReductionEnum.None);

            int initialPosition = 5000;
            focuserMediatorMock.Setup(x => x.GetInfo()).Returns(new FocuserInfo() { Connected = true, Position = initialPosition });
            int position = initialPosition;
            focuserMediatorMock
                .Setup(x => x.MoveFocuserRelative(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int y, CancellationToken c) => { position = position + y; return position; });
            focuserMediatorMock
                .Setup(x => x.MoveFocuser(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int y, CancellationToken c) => { position = y; return position; });

            imagingMediatorMock
                .SetupSequence(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()))
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(twoStepExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(twoStepExposure)
                .ReturnsAsync(focusedExposure);

            var sut = new AutoFocusVM(profileServiceMock.Object, cameraMediatorMock.Object, fwMediatorMock.Object, focuserMediatorMock.Object, guiderMediatorMock.Object, imagingMediatorMock.Object, dataFactoryUtility.StarDetectionSelectorMock.Object, dataFactoryUtility.StarAnnotatorSelectorMock.Object);

            var imagingFilter = new FilterInfo();

            var report = await sut.StartAutoFocus(imagingFilter, ct, new Progress<ApplicationStatus>());

            position.Should().Be(5000);
            report.CalculatedFocusPoint.Position.Should().Be(5000);
            report.MeasurePoints.Should().HaveCount(5);
            imagingMediatorMock.Verify(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()), Times.Exactly(7));
            VerifyAutofocusMeasurements(7);
        }

        [Test]
        public async Task StartAutofocus_Trendlines_WithCameraDownloadFailures_FiveMeasurePoints_FocusStillAtInitialPosition() {
            var ct = new CancellationToken();

            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusMethod).Returns(AFMethodEnum.STARHFR);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusCurveFitting).Returns(AFCurveFittingEnum.TRENDLINES);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusNumberOfFramesPerPoint).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusInnerCropRatio).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusOuterCropRatio).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusInitialOffsetSteps).Returns(2);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusStepSize).Returns(100);

            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.StarSensitivity).Returns(StarSensitivityEnum.Normal);
            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.NoiseReduction).Returns(NoiseReductionEnum.None);

            int initialPosition = 5000;
            focuserMediatorMock.Setup(x => x.GetInfo()).Returns(new FocuserInfo() { Connected = true, Position = initialPosition });
            int position = initialPosition;
            focuserMediatorMock
                .Setup(x => x.MoveFocuserRelative(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int y, CancellationToken c) => { position = position + y; return position; });
            focuserMediatorMock
                .Setup(x => x.MoveFocuser(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int y, CancellationToken c) => { position = y; return position; });

            imagingMediatorMock
                .SetupSequence(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()))
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync((IExposureData)null!)
                .ReturnsAsync(twoStepExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync((IExposureData)null!)
                .ReturnsAsync((IExposureData)null!)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(twoStepExposure)
                .ReturnsAsync(focusedExposure);

            var sut = new AutoFocusVM(profileServiceMock.Object, cameraMediatorMock.Object, fwMediatorMock.Object, focuserMediatorMock.Object, guiderMediatorMock.Object, imagingMediatorMock.Object, dataFactoryUtility.StarDetectionSelectorMock.Object, dataFactoryUtility.StarAnnotatorSelectorMock.Object);

            var imagingFilter = new FilterInfo();

            var report = await sut.StartAutoFocus(imagingFilter, ct, new Progress<ApplicationStatus>());

            position.Should().Be(5000);
            report.CalculatedFocusPoint.Position.Should().Be(5000);
            report.MeasurePoints.Should().HaveCount(5);
            imagingMediatorMock.Verify(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()), Times.Exactly(10));
            VerifyAutofocusMeasurements(7);
        }

        [Test]
        public async Task StartAutofocus_TrendHyperbolic_ShiftedRightRun_SixMeasurePoints_RecoversFocusPosition() {
            var ct = new CancellationToken();

            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusMethod).Returns(AFMethodEnum.STARHFR);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusCurveFitting).Returns(AFCurveFittingEnum.TRENDHYPERBOLIC);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusNumberOfFramesPerPoint).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusInnerCropRatio).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusOuterCropRatio).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusInitialOffsetSteps).Returns(2);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusStepSize).Returns(100);

            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.StarSensitivity).Returns(StarSensitivityEnum.Normal);
            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.NoiseReduction).Returns(NoiseReductionEnum.None);

            int initialPosition = 5100;
            focuserMediatorMock.Setup(x => x.GetInfo()).Returns(new FocuserInfo() { Connected = true, Position = initialPosition });
            int position = initialPosition;
            focuserMediatorMock
                .Setup(x => x.MoveFocuserRelative(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int y, CancellationToken c) => { position = position + y; return position; });
            focuserMediatorMock
                .Setup(x => x.MoveFocuser(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int y, CancellationToken c) => { position = y; return position; });

            imagingMediatorMock
                .SetupSequence(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()))
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(threeStepExposure)
                .ReturnsAsync(twoStepExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(twoStepExposure)
                .ReturnsAsync(focusedExposure);

            var sut = new AutoFocusVM(profileServiceMock.Object, cameraMediatorMock.Object, fwMediatorMock.Object, focuserMediatorMock.Object, guiderMediatorMock.Object, imagingMediatorMock.Object, dataFactoryUtility.StarDetectionSelectorMock.Object, dataFactoryUtility.StarAnnotatorSelectorMock.Object);

            var imagingFilter = new FilterInfo();

            var report = await sut.StartAutoFocus(imagingFilter, ct, new Progress<ApplicationStatus>());

            // The asymmetric samples give a 5004.1023 trend intersection and a 5000 hyperbolic minimum.
            report.CalculatedFocusPoint.Position.Should().Be(5002);
            position.Should().Be((int)report.CalculatedFocusPoint.Position);
            report.MeasurePoints.Should().HaveCount(6);
            imagingMediatorMock.Verify(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()), Times.Exactly(8));
            VerifyAutofocusMeasurements(8);
        }

        [Test]
        public async Task StartAutofocus_Hyperbolic_NoStarsAtOutermostPoint_IgnoresPointAndFindsFocus() {
            AutoFocusVM sut = CreateFivePointRun(AFMethodEnum.STARHFR, framesPerPoint: 1,
                focusedExposure,
                starlessExposure,
                oneStepExposure,
                focusedExposure,
                oneStepExposure,
                twoStepExposure,
                focusedExposure);

            var report = await sut.StartAutoFocus(new FilterInfo(), CancellationToken.None, new Progress<ApplicationStatus>());

            report.Should().NotBeNull("a point without stars must not end the autofocus run");
            report.CalculatedFocusPoint.Position.Should().BeApproximately(5000, 1);
            report.MeasurePoints.Should().HaveCount(5);
            sut.FocusPoints.Single(x => x.X == 5200).Y.Should().Be(0);
            sut.FocusPoints.Single(x => x.X == 5200).ErrorY.Should().Be(1000);
            VerifyAutofocusMeasurements(7);
        }

        [Test]
        public async Task StartAutofocus_CropRatio_RequestsSubSampleOnlyFromCameraThatSupportsIt([Values(1.0, 0.5)] double innerCropRatio, [Values(1.0, 0.5)] double outerCropRatio, [Values] bool canSubSample) {
            AutoFocusVM sut = CreateFivePointRun(AFMethodEnum.STARHFR, framesPerPoint: 1,
                focusedExposure,
                twoStepExposure,
                oneStepExposure,
                focusedExposure,
                oneStepExposure,
                twoStepExposure,
                focusedExposure);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusInnerCropRatio).Returns(innerCropRatio);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusOuterCropRatio).Returns(outerCropRatio);
            cameraMediatorMock.Setup(x => x.GetInfo()).Returns(new CameraInfo() { Connected = true, CanSubSample = canSubSample, XSize = 1000, YSize = 800 });
            bool isSubSample = canSubSample && (innerCropRatio < 1 || outerCropRatio < 1);

            await sut.StartAutoFocus(new FilterInfo(), CancellationToken.None, new Progress<ApplicationStatus>());

            imagingMediatorMock.Verify(x => x.CaptureImage(
                It.Is<CaptureSequence>(sequence => sequence.EnableSubSample == isSubSample && (sequence.SubSambleRectangle != null) == isSubSample),
                It.IsAny<CancellationToken>(),
                It.IsAny<IProgress<ApplicationStatus>>(),
                It.IsAny<string>()), Times.Exactly(7));
        }

        [Test]
        public async Task StartAutofocus_SeveralFramesPerPoint_AveragesOnlyFramesWithStars() {
            AutoFocusVM sut = CreateFivePointRun(AFMethodEnum.STARHFR, framesPerPoint: 3,
                focusedExposure, starlessExposure, focusedExposure,
                starlessExposure, twoStepExposure, starlessExposure,
                oneStepExposure, oneStepExposure, starlessExposure,
                focusedExposure, focusedExposure, focusedExposure,
                oneStepExposure, oneStepExposure, oneStepExposure,
                starlessExposure, starlessExposure, starlessExposure,
                focusedExposure, focusedExposure, focusedExposure);

            var report = await sut.StartAutoFocus(new FilterInfo(), CancellationToken.None, new Progress<ApplicationStatus>());

            report.Should().NotBeNull();
            report.CalculatedFocusPoint.Position.Should().BeApproximately(5000, 1);
            report.InitialFocusPoint.Value.Should().BeApproximately(1, 1e-9);
            sut.FocusPoints.Select(x => x.X).Should().Equal(4800, 4900, 5000, 5100, 5200);
            sut.FocusPoints.Select(x => Math.Round(x.Y, 9)).Should().Equal(0, Math.Round(Math.Sqrt(2), 9), 1, Math.Round(Math.Sqrt(2), 9), Math.Round(Math.Sqrt(5), 9));
            sut.FocusPoints.Select(x => Math.Round(x.ErrorY, 9)).Should().Equal(1000, 0.1, 0.1, 0.1, 0.1);
            VerifyAutofocusMeasurements(21);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task StartAutofocus_RunFailsDuringAnEvaluation_ShowsNoImageAfterTheRun(bool failingCapture) {
            AutoFocusVM sut = CreateFivePointRun(AFMethodEnum.STARHFR, framesPerPoint: failingCapture ? 2 : 1, focusedExposure, focusedExposure);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.RSquaredThreshold).Returns(0.7);
            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.AnnotateImage).Returns(true);
            var detection = new TaskCompletionSource<StarDetectionResult>();
            SetupDetection((_, _) => detection.Task);
            if (failingCapture) {
                imagingMediatorMock
                    .SetupSequence(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()))
                    .ReturnsAsync(focusedExposure)
                    .ThrowsAsync(new InvalidOperationException("Camera failed"));
            } else {
                focuserMediatorMock
                    .SetupSequence(x => x.MoveFocuserRelative(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(5200)
                    .ThrowsAsync(new InvalidOperationException("Focuser failed"));
            }

            var report = await sut.StartAutoFocus(new FilterInfo(), CancellationToken.None, new Progress<ApplicationStatus>()).WaitAsync(TimeSpan.FromSeconds(30));
            VerifyAutofocusMeasurements(1);

            // Runs the rest of the evaluation before it returns
            detection.SetResult(new StarDetectionResult { AverageHFR = 1, HFRStdDev = 0.1 });

            report.Should().BeNull();
            imagingMediatorMock.Verify(x => x.SetImage(It.IsAny<System.Windows.Media.Imaging.BitmapSource>()), Times.Never);
        }

        [Test]
        public async Task StartAutofocus_RunFailsDuringTheAnnotation_ShowsNoImageAfterTheRun() {
            AutoFocusVM sut = CreateFivePointRun(AFMethodEnum.STARHFR, framesPerPoint: 2, focusedExposure, focusedExposure);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.RSquaredThreshold).Returns(0.7);
            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.AnnotateImage).Returns(true);
            var annotating = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var annotation = new TaskCompletionSource<System.Windows.Media.Imaging.BitmapSource>();
            dataFactoryUtility.StarAnnotatorMock
                .Setup(x => x.GetAnnotatedImage(
                    It.IsAny<StarDetectionParams>(),
                    It.IsAny<StarDetectionResult>(),
                    It.IsAny<System.Windows.Media.Imaging.BitmapSource>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()))
                .Returns(() => {
                    annotating.TrySetResult();
                    return annotation.Task;
                });
            int captures = 0;
            imagingMediatorMock
                .Setup(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()))
                .Returns(async () => {
                    if (++captures == 1) {
                        return focusedExposure;
                    }

                    await annotating.Task;
                    throw new InvalidOperationException("Camera failed");
                });

            var report = await sut.StartAutoFocus(new FilterInfo(), CancellationToken.None, new Progress<ApplicationStatus>()).WaitAsync(TimeSpan.FromSeconds(30));
            annotation.SetResult(null!);
            // The evaluation can still be on its way to the annotation
            await Task.Delay(100);

            report.Should().BeNull();
            annotating.Task.IsCompleted.Should().BeTrue();
            imagingMediatorMock.Verify(x => x.SetImage(It.IsAny<System.Windows.Media.Imaging.BitmapSource>()), Times.Never);
        }

        [Test]
        public async Task StartAutofocus_ContrastStatistics_SeveralFramesPerPoint_AveragesAllFrames() {
            IExposureData flat = CreateExposure(0, 1000, 1000, 1000, 1000);
            IExposureData low = CreateExposure(0, 900, 1100, 900, 1100);
            IExposureData medium = CreateExposure(0, 700, 1300, 700, 1300);
            IExposureData high = CreateExposure(0, 500, 1500, 500, 1500);
            AutoFocusVM sut = CreateFivePointRun(AFMethodEnum.CONTRASTDETECTION, framesPerPoint: 2,
                low, flat,
                medium, flat,
                high, flat,
                medium, flat,
                low, flat,
                high, flat);

            var report = await sut.StartAutoFocus(new FilterInfo(), CancellationToken.None, new Progress<ApplicationStatus>());

            report.Should().NotBeNull();
            IImageStatistics statistics = await (await high.ToImageData(null, CancellationToken.None)).Statistics;
            sut.FocusPoints.Single(x => x.X == 5000).Y.Should().BeApproximately(100 * statistics.StDev / statistics.Mean / 2, 1e-9);
        }

        [Test]
        public async Task StartAutofocus_Trendlines_InfiniteRun_Prevent() {
            var ct = new CancellationToken();

            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusMethod).Returns(AFMethodEnum.STARHFR);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusCurveFitting).Returns(AFCurveFittingEnum.TRENDLINES);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusNumberOfFramesPerPoint).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusInnerCropRatio).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusOuterCropRatio).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusInitialOffsetSteps).Returns(4);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusStepSize).Returns(100);

            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.StarSensitivity).Returns(StarSensitivityEnum.Normal);
            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.NoiseReduction).Returns(NoiseReductionEnum.None);

            int initialPosition = 5000;
            int position = initialPosition;
            focuserMediatorMock.Setup(x => x.GetInfo()).Returns(new FocuserInfo() { Connected = true, Position = position });
            focuserMediatorMock
                .Setup(x => x.MoveFocuserRelative(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int y, CancellationToken c) => { position = position + y; return position; });
            focuserMediatorMock
                .Setup(x => x.MoveFocuser(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int y, CancellationToken c) => { position = y; return position; });

            imagingMediatorMock
                .SetupSequence(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()))
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure)
                .ReturnsAsync(focusedExposure)
                .ReturnsAsync(oneStepExposure);

            var sut = new AutoFocusVM(profileServiceMock.Object, cameraMediatorMock.Object, fwMediatorMock.Object, focuserMediatorMock.Object, guiderMediatorMock.Object, imagingMediatorMock.Object, dataFactoryUtility.StarDetectionSelectorMock.Object, dataFactoryUtility.StarAnnotatorSelectorMock.Object);

            var imagingFilter = new FilterInfo();

            var report = await sut.StartAutoFocus(imagingFilter, ct, new Progress<ApplicationStatus>());

            position.Should().Be(5000);
            report.Should().BeNull();

            imagingMediatorMock.Verify(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()), Times.Exactly(42));
            VerifyAutofocusMeasurements(42);
        }

        /// <summary>
        /// Measures at 5200, 5100, 5000, 4900 and 4800 with a hyperbolic fit for the star HFR method
        /// </summary>
        private void SetupDetection(Func<IRenderedImage, CancellationToken, Task<StarDetectionResult>> detect) {
            dataFactoryUtility.StarDetectionMock
                .Setup(x => x.Detect(
                    It.IsAny<IRenderedImage>(),
                    It.IsAny<PixelFormat>(),
                    It.IsAny<StarDetectionParams>(),
                    It.IsAny<IProgress<ApplicationStatus>>(),
                    It.IsAny<CancellationToken>()))
                .Returns((IRenderedImage image, PixelFormat _, StarDetectionParams _, IProgress<ApplicationStatus> _, CancellationToken token) => detect(image, token));
        }

        private AutoFocusVM CreateFivePointRun(AFMethodEnum method, int framesPerPoint, params IExposureData[] exposures) {
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusMethod).Returns(method);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.ContrastDetectionMethod).Returns(ContrastDetectionMethodEnum.Statistics);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusCurveFitting).Returns(AFCurveFittingEnum.HYPERBOLIC);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusNumberOfFramesPerPoint).Returns(framesPerPoint);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusInnerCropRatio).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusOuterCropRatio).Returns(1);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusInitialOffsetSteps).Returns(2);
            profileServiceMock.SetupGet(x => x.ActiveProfile.FocuserSettings.AutoFocusStepSize).Returns(100);
            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.StarSensitivity).Returns(StarSensitivityEnum.Normal);
            profileServiceMock.SetupGet(x => x.ActiveProfile.ImageSettings.NoiseReduction).Returns(NoiseReductionEnum.None);

            int position = 5000;
            focuserMediatorMock.Setup(x => x.GetInfo()).Returns(new FocuserInfo() { Connected = true, Position = position });
            focuserMediatorMock
                .Setup(x => x.MoveFocuserRelative(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int y, CancellationToken c) => { position = position + y; return position; });
            focuserMediatorMock
                .Setup(x => x.MoveFocuser(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int y, CancellationToken c) => { position = y; return position; });

            var captures = new Queue<IExposureData>(exposures);
            imagingMediatorMock
                .Setup(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()))
                .ReturnsAsync(() => captures.Dequeue());

            return new AutoFocusVM(profileServiceMock.Object, cameraMediatorMock.Object, fwMediatorMock.Object, focuserMediatorMock.Object, guiderMediatorMock.Object, imagingMediatorMock.Object, dataFactoryUtility.StarDetectionSelectorMock.Object, dataFactoryUtility.StarAnnotatorSelectorMock.Object);
        }

        private IExposureData CreateExposure(double hfr) {
            return CreateExposure(hfr, 100, 200, 300, 400);
        }

        private IExposureData CreateExposure(double hfr, params ushort[] pixels) {
            IImageData imageData = dataFactoryUtility.ImageDataFactory.CreateBaseImageData(pixels, 2, 2, 16, false, new ImageMetaData());
            measurements.Add(imageData, hfr);

            return dataFactoryUtility.ExposureDataFactory.CreateCachedExposureData(imageData);
        }

        private void VerifyAutofocusMeasurements(int count) {
            dataFactoryUtility.StarDetectionMock.Verify(x => x.Detect(
                It.IsAny<IRenderedImage>(),
                PixelFormats.Gray16,
                It.Is<StarDetectionParams>(parameters => parameters.IsAutoFocus
                    && parameters.Sensitivity == StarSensitivityEnum.Normal
                    && parameters.NoiseReduction == NoiseReductionEnum.None
                    && !parameters.UseROI
                    && parameters.NumberOfAFStars == 0),
                It.IsAny<IProgress<ApplicationStatus>>(),
                It.IsAny<CancellationToken>()), Times.Exactly(count));
        }
    }
}
