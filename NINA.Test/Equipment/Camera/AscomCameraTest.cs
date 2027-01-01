#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using ASCOM.Common.DeviceInterfaces;
using FluentAssertions;
using Moq;
using NINA.Core.Model.Equipment;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Model;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace NINA.Test.Equipment.Camera {

    [TestFixture]
    public class AscomCameraTest {

        [Test]
        public async Task Connect_WhenAsymmetricBinningIsWithinLimit_ProvidesEveryCombination() {
            var (camera, _) = CreateCamera(2, 3, true);

            var connected = await camera.Connect(CancellationToken.None);

            connected.Should().BeTrue();
            camera.BinningModes.Should().Equal(
                new BinningMode(1, 1),
                new BinningMode(1, 2),
                new BinningMode(1, 3),
                new BinningMode(2, 1),
                new BinningMode(2, 2),
                new BinningMode(2, 3));
        }

        [Test]
        public async Task Connect_WhenAsymmetricBinningExceedsLimit_ClampsSelectableModes() {
            var (camera, _) = CreateCamera(17, 17, true);

            var connected = await camera.Connect(CancellationToken.None);

            connected.Should().BeTrue();
            camera.BinningModes.Should().HaveCount(256);
            camera.BinningModes.Should().Contain(new BinningMode(16, 16));
            camera.BinningModes.Should().NotContain(new BinningMode(17, 1));
            camera.BinningModes.Should().NotContain(new BinningMode(1, 17));
        }

        [TestCase(16, 16, 16, 16)]
        [TestCase(17, 2, 16, 2)]
        [TestCase(2, 17, 2, 16)]
        public async Task Connect_WhenAsymmetricBinningReachesLimit_ClampsAxesIndependently(
            short maxBinX,
            short maxBinY,
            short expectedMaxBinX,
            short expectedMaxBinY) {
            var (camera, _) = CreateCamera(maxBinX, maxBinY, true);

            var connected = await camera.Connect(CancellationToken.None);

            connected.Should().BeTrue();
            camera.BinningModes.Should().HaveCount(expectedMaxBinX * expectedMaxBinY);
            camera.BinningModes.Should().Contain(new BinningMode(expectedMaxBinX, expectedMaxBinY));
            camera.BinningModes.Should().OnlyContain(mode => mode.X <= expectedMaxBinX && mode.Y <= expectedMaxBinY);
        }

        [TestCase(0, 2)]
        [TestCase(2, 0)]
        [TestCase(-1, 2)]
        [TestCase(2, -1)]
        public async Task Connect_WhenAsymmetricBinningLimitIsNotPositive_FallsBackToOne(short maxBinX, short maxBinY) {
            var (camera, _) = CreateCamera(maxBinX, maxBinY, true);

            var connected = await camera.Connect(CancellationToken.None);

            connected.Should().BeTrue();
            camera.BinningModes.Should().HaveCount(2);
            camera.BinningModes.Should().Contain(new BinningMode(1, 1));
            camera.BinningModes.Should().Contain(new BinningMode(Math.Max(maxBinX, (short)1), Math.Max(maxBinY, (short)1)));
        }

        [TestCase(2048)]
        [TestCase(short.MaxValue)]
        public async Task Connect_WhenAsymmetricBinningLimitIsExtreme_BoundsModesAndPreservesReportedCapabilities(short reportedMaximum) {
            var (camera, driver) = CreateCamera(reportedMaximum, reportedMaximum, true);

            var connected = await camera.Connect(CancellationToken.None);

            connected.Should().BeTrue();
            camera.BinningModes.Should().HaveCount(256);
            camera.BinningModes.Should().Contain(new BinningMode(1, 1));
            camera.BinningModes.Should().Contain(new BinningMode(16, 16));
            driver.VerifyGet(x => x.MaxBinX, Times.Once);
            driver.VerifyGet(x => x.MaxBinY, Times.Once);
            driver.VerifyGet(x => x.CanAsymmetricBin, Times.Once);
            camera.MaxBinX.Should().Be(reportedMaximum);
            camera.MaxBinY.Should().Be(reportedMaximum);
        }

        [Test]
        public async Task Connect_WhenSymmetricBinningExceedsLimit_ProvidesBoundedSquareModes() {
            var (camera, _) = CreateCamera(17, 17, false);

            var connected = await camera.Connect(CancellationToken.None);

            connected.Should().BeTrue();
            camera.BinningModes.Should().HaveCount(16);
            camera.BinningModes.Should().ContainInOrder(Enumerable.Range(1, 16).Select(bin => new BinningMode((short)bin, (short)bin)));
            camera.BinningModes.Should().OnlyContain(mode => mode.X == mode.Y);
        }

        [TestCase(null, 60)]
        [TestCase("", 60)]
        [TestCase("invalid", 60)]
        [TestCase("2026-09-10T01:02:03Z", double.NaN)]
        public async Task DownloadExposure_WhenDriverTimingIsInvalid_UsesObservedTimestamps(string? timestamp, double duration) {
            var factory = new Mock<IExposureDataFactory>();
            factory.Setup(x => x.CreateFlipped2DExposureData(It.IsAny<Array>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<ImageMetaData>()))
                .Returns<Array, int, bool, ImageMetaData>((pixels, bitDepth, isBayered, metadata) =>
                    new Flipped2DExposureData(pixels, bitDepth, isBayered, metadata, Mock.Of<IImageDataFactory>()));

            var (camera, driver) = CreateCamera(1, 1, false, factory.Object);
            driver.SetupGet(x => x.LastExposureStartTime).Returns(timestamp!);
            driver.SetupGet(x => x.LastExposureDuration).Returns(duration);
            driver.SetupGet(x => x.BinX).Returns(1);
            driver.SetupGet(x => x.BinY).Returns(1);
            driver.SetupGet(x => x.CameraXSize).Returns(2);
            driver.SetupGet(x => x.CameraYSize).Returns(2);
            driver.SetupGet(x => x.ReadoutModes).Returns(new List<string> { "Default" });
            driver.SetupGet(x => x.ImageReady).Returns(true);
            driver.SetupGet(x => x.ImageArray).Returns(new int[,] { { 42, 43 }, { 44, 45 } });
            await camera.Connect(CancellationToken.None);

            var before = DateTime.UtcNow;
            camera.StartExposure(new CaptureSequence { ExposureTime = 2 });
            await camera.WaitUntilExposureIsReady(CancellationToken.None);
            var after = DateTime.UtcNow;

            var frame = await camera.DownloadExposure(CancellationToken.None);

            frame.Should().NotBeNull();
            driver.VerifyGet(x => x.ImageArray, Times.Once);
            frame.MetaData.Image.ExposureStart.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
            frame.MetaData.Image.ExposureMidPoint.Should().BeOnOrAfter(frame.MetaData.Image.ExposureStart).And.BeOnOrBefore(after);
        }

        [Test]
        public async Task DownloadExposure_WhenImageArrayReadFails_DoesNotReturnThePreviousFrame() {
            var factory = new Mock<IExposureDataFactory>();
            factory.Setup(x => x.CreateFlipped2DExposureData(It.IsAny<Array>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<ImageMetaData>()))
                .Returns<Array, int, bool, ImageMetaData>((pixels, bitDepth, isBayered, metadata) =>
                    new Flipped2DExposureData(pixels, bitDepth, isBayered, metadata, Mock.Of<IImageDataFactory>()));

            var (camera, driver) = CreateCamera(1, 1, false, factory.Object);
            driver.SetupGet(x => x.BinX).Returns(1);
            driver.SetupGet(x => x.BinY).Returns(1);
            driver.SetupGet(x => x.ReadoutModes).Returns(new List<string> { "Default" });
            driver.SetupGet(x => x.ImageReady).Returns(true);
            driver.SetupGet(x => x.ImageArray).Returns(new int[,] { { 42, 43 }, { 44, 45 } });
            await camera.Connect(CancellationToken.None);
            var first = await camera.DownloadExposure(CancellationToken.None);
            driver.SetupGet(x => x.ImageArray).Throws(new InvalidOperationException("Readout failed"));

            var second = await camera.DownloadExposure(CancellationToken.None);

            first.Should().NotBeNull();
            second.Should().BeNull();
            factory.Verify(
                x => x.CreateFlipped2DExposureData(It.IsAny<Array>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<ImageMetaData>()),
                Times.Once);
        }

        [TestCase(SensorType.Monochrome)]
        [TestCase(SensorType.RGGB)]
        public async Task DownloadExposure_ComDriver_EqualsTheFrameOfTheAscomLibrary(SensorType sensorType) {
            var image = new int[,] { { 11, 12, 13 }, { 21, 22, 70000 } };
            var factories = CreateFactories();
            var (camera, driver) = CreateCamera(1, 1, false, factories.ExposureDataFactory);
            driver.SetupGet(x => x.SensorType).Returns(sensorType);
            driver.SetupGet(x => x.MaxADU).Returns(65535);
            driver.SetupGet(x => x.BinX).Returns(1);
            driver.SetupGet(x => x.BinY).Returns(1);
            driver.SetupGet(x => x.ReadoutModes).Returns(new List<string> { "Default" });
            driver.SetupGet(x => x.ImageReady).Returns(true);
            driver.SetupGet(x => x.ImageArray).Returns(image);
            var comDriver = new ComTestDriver(_ => image) { SensorType = sensorType };

            var expected = (Flipped2DExposureData)await Download(camera);
            var frame = await Download(CreateComCamera(comDriver, factories.ExposureDataFactory));

            var actual = frame.Should().BeOfType<Flipped2DExposureData>().Subject;
            actual.Width.Should().Be(2).And.Be(expected.Width);
            actual.Height.Should().Be(3).And.Be(expected.Height);
            actual.BitDepth.Should().Be(expected.BitDepth);
            actual.IsBayered.Should().Be(sensorType != SensorType.Monochrome).And.Be(expected.IsBayered);
            actual.Create32BitData.Should().Be(expected.Create32BitData);
            var expectedImage = await expected.ToImageData();
            var actualImage = await actual.ToImageData();
            actualImage.Properties.Should().BeEquivalentTo(expectedImage.Properties);
            actualImage.Data.FlatArray.Should().Equal(11, 21, 12, 22, 13, 4464).And.Equal(expectedImage.Data.FlatArray);
            comDriver.Reads.Should().Be(1);
        }

        [Test]
        public async Task DownloadExposure_ReadsOfTheComDriverFail_LogsEveryErrorOfThreeAttempts() {
            var driver = new ComTestDriver(read => throw new COMException($"Readout {read} failed", unchecked((int)0x80040500)));
            var camera = CreateComCamera(driver, CreateFactories().ExposureDataFactory);
            var log = new ExceptionMessages();
            ILogger previousLogger = Log.Logger;
            using Logger logger = new LoggerConfiguration().MinimumLevel.Error().WriteTo.Sink(log).CreateLogger();

            Log.Logger = logger;
            try {
                (await Download(camera)).Should().BeNull();
            } finally {
                Log.Logger = previousLogger;
            }

            driver.Reads.Should().Be(3);
            log.Messages.Where(x => x.StartsWith("Readout")).Should().Equal("Readout 1 failed", "Readout 2 failed", "Readout 3 failed");
        }

        [Test]
        public async Task DownloadExposure_ComDriverAndDerivedFactory_LetsTheFactoryCreateTheFrame() {
            var factory = new DerivedExposureDataFactory();
            var driver = new ComTestDriver(_ => new int[,] { { 11, 12, 13 }, { 21, 22, 23 } });

            var frame = await Download(CreateComCamera(driver, factory));

            frame.Should().NotBeNull().And.BeSameAs(factory.Frame);
        }

        private static ImageDataFactoryTestUtility CreateFactories() {
            var factories = new ImageDataFactoryTestUtility();
            factories.ProfileServiceMock.SetupGet(x => x.ActiveProfile.CameraSettings.ASCOMCreate32BitData).Returns(true);

            return factories;
        }

        private static async Task<IExposureData> Download(AscomCamera camera) {
            (await camera.Connect(CancellationToken.None)).Should().BeTrue();

            return await camera.DownloadExposure(CancellationToken.None);
        }

        [Test]
        public async Task DownloadExposure_AfterConversion_DoesNotKeepTheDriverArrayAlive() {
            var factory = new Mock<IExposureDataFactory>();
            factory.Setup(x => x.CreateFlipped2DExposureData(It.IsAny<Array>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<ImageMetaData>()))
                .Returns(new Flipped2DExposureData(new int[1, 1], 16, false, new ImageMetaData(), Mock.Of<IImageDataFactory>()));

            var (camera, driver) = CreateCamera(1, 1, false, factory.Object);
            WeakReference? driverArray = null;
            driver.SetupGet(x => x.BinX).Returns(1);
            driver.SetupGet(x => x.BinY).Returns(1);
            driver.SetupGet(x => x.ReadoutModes).Returns(new List<string> { "Default" });
            driver.SetupGet(x => x.ImageReady).Returns(true);
            driver.SetupGet(x => x.ImageArray).Returns(() => {
                var array = new int[64, 64];
                driverArray = new WeakReference(array);
                return array;
            });
            await camera.Connect(CancellationToken.None);

            await camera.DownloadExposure(CancellationToken.None);
            // Moq records the arguments and return values of every call
            driver.Invocations.Clear();
            factory.Invocations.Clear();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            driverArray.Should().NotBeNull();
            driverArray!.IsAlive.Should().BeFalse();
            GC.KeepAlive(camera);
        }

        [Test]
        public async Task WaitUntilExposureIsReady_QueriesFailAfterThePreviousFrame_KeepsWaiting() {
            var (camera, driver) = CreateCamera(1, 1, false);
            driver.SetupGet(x => x.ReadoutModes).Returns(new List<string> { "Default" });
            driver.SetupGet(x => x.BinX).Returns(1);
            driver.SetupGet(x => x.BinY).Returns(1);
            driver.SetupGet(x => x.ImageReady).Returns(true);
            await camera.Connect(CancellationToken.None);
            camera.StartExposure(new CaptureSequence { ExposureTime = 0 });
            await camera.WaitUntilExposureIsReady(CancellationToken.None);
            int queries = 0;
            driver.SetupGet(x => x.ImageReady).Returns(() => {
                queries++;
                return queries <= 3 ? throw new InvalidOperationException("Busy") : queries >= 6;
            });

            camera.StartExposure(new CaptureSequence { ExposureTime = 0 });
            await camera.WaitUntilExposureIsReady(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30));

            queries.Should().Be(6);
        }

        [Test]
        public async Task DownloadExposure_QueriesFailAfterTheExposureWasReady_DoesNotWait() {
            var factory = new Mock<IExposureDataFactory>();
            factory.Setup(x => x.CreateFlipped2DExposureData(It.IsAny<Array>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<ImageMetaData>()))
                .Returns(new Flipped2DExposureData(new int[1, 1], 16, false, new ImageMetaData(), Mock.Of<IImageDataFactory>()));
            var (camera, driver) = CreateCamera(1, 1, false, factory.Object);
            driver.SetupGet(x => x.ReadoutModes).Returns(new List<string> { "Default" });
            driver.SetupGet(x => x.BinX).Returns(1);
            driver.SetupGet(x => x.BinY).Returns(1);
            driver.SetupGet(x => x.ImageArray).Returns(new int[1, 1]);
            driver.SetupGet(x => x.ImageReady).Returns(true);
            await camera.Connect(CancellationToken.None);
            camera.StartExposure(new CaptureSequence { ExposureTime = 0 });
            await camera.WaitUntilExposureIsReady(CancellationToken.None);
            driver.SetupGet(x => x.ImageReady).Throws(new InvalidOperationException("Busy"));

            var frame = await camera.DownloadExposure(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30));

            frame.Should().NotBeNull();
        }

        [Test]
        public async Task ImageReady_DriverReportsItsWholeState_AsksOnlyForTheProperty() {
            var (camera, driver) = CreateCamera(1, 1, false);
            driver.SetupGet(x => x.ReadoutModes).Returns(new List<string> { "Default" });
            driver.SetupGet(x => x.ImageReady).Returns(true);
            driver.SetupGet(x => x.CCDTemperature).Returns(20);
            driver.SetupGet(x => x.DeviceState).Returns(new List<StateValue> {
                new StateValue(nameof(ICameraV4.ImageReady), false),
                new StateValue(nameof(ICameraV4.CCDTemperature), -10d)
            });
            await camera.Connect(CancellationToken.None);
            driver.Invocations.Clear();

            camera.ImageReady.Should().BeTrue();

            driver.VerifyGet(x => x.DeviceState, Times.Never);
            camera.Temperature.Should().Be(-10);
        }

        [Test]
        public async Task WaitUntilExposureIsReady_ExposureEndsBetweenTwoSlowQueries_NoticesTheEndQuickly() {
            TimeSpan exposureTime = TimeSpan.FromMilliseconds(250);
            var delays = new List<TimeSpan>();

            for (int i = 0; i < 5; i++) {
                var elapsed = new Stopwatch();
                var (camera, driver) = CreateCamera(1, 1, false);
                driver.SetupGet(x => x.ReadoutModes).Returns(new List<string> { "Default" });
                driver.SetupGet(x => x.BinX).Returns(1);
                driver.SetupGet(x => x.BinY).Returns(1);
                driver.Setup(x => x.StartExposure(It.IsAny<double>(), It.IsAny<bool>())).Callback(elapsed.Restart);
                driver.SetupGet(x => x.ImageReady).Returns(() => elapsed.Elapsed >= exposureTime);
                await camera.Connect(CancellationToken.None);

                camera.StartExposure(new CaptureSequence(exposureTime.TotalSeconds, CaptureSequence.ImageTypes.LIGHT, null, new BinningMode(1, 1), 1));
                await camera.WaitUntilExposureIsReady(CancellationToken.None);
                delays.Add(elapsed.Elapsed - exposureTime);
            }

            // The fastest of several runs, because a busy PC can delay each of them
            delays.Min().Should().BeLessThan(TimeSpan.FromMilliseconds(30));
        }

        private static (AscomCamera Camera, Mock<ICameraV4> Driver) CreateCamera(
            short maxBinX, short maxBinY, bool canAsymmetricBin, IExposureDataFactory? exposureDataFactory = null) {
            var driver = new Mock<ICameraV4>();
            driver.SetupProperty(x => x.Connected, false);
            driver.SetupGet(x => x.SensorType).Returns(SensorType.Monochrome);
            driver.SetupGet(x => x.MaxBinX).Returns(maxBinX);
            driver.SetupGet(x => x.MaxBinY).Returns(maxBinY);
            driver.SetupGet(x => x.CanAsymmetricBin).Returns(canAsymmetricBin);
            driver.SetupGet(x => x.Name).Returns("Test ASCOM Camera");

            var camera = new TestAscomCamera(driver.Object, CreateProfileService(), exposureDataFactory ?? Mock.Of<IExposureDataFactory>());
            return (camera, driver);
        }

        private static AscomCamera CreateComCamera(ComTestDriver driver, IExposureDataFactory exposureDataFactory) {
            return new TestAscomCamera(ComImageReaderTest.CreateCamera(driver), CreateProfileService(), exposureDataFactory);
        }

        private static IProfileService CreateProfileService() {
            var profileService = new Mock<IProfileService>();
            profileService.SetupGet(x => x.ActiveProfile.CameraSettings.ASCOMAllowUnevenPixelDimension).Returns(false);

            return profileService.Object;
        }

        private sealed class DerivedExposureDataFactory : ExposureDataFactory, IExposureDataFactory {
            public Flipped2DExposureData? Frame { get; private set; }

            public DerivedExposureDataFactory() : base(Mock.Of<IImageDataFactory>(), Mock.Of<IProfileService>(), null, null) {
            }

            public new Flipped2DExposureData CreateFlipped2DExposureData(Array flipped2DArray, int bitDepth, bool isBayered, ImageMetaData metaData) {
                return Frame = new Flipped2DExposureData(flipped2DArray, bitDepth, isBayered, metaData, imageDataFactory);
            }
        }

        private sealed class ExceptionMessages : ILogEventSink {
            public ConcurrentQueue<string> Messages { get; } = new();

            public void Emit(LogEvent logEvent) {
                if (logEvent.Exception != null) {
                    Messages.Enqueue(logEvent.Exception.Message);
                }
            }
        }

        private sealed class TestAscomCamera : AscomCamera {
            private readonly ICameraV4 driver;

            public TestAscomCamera(ICameraV4 driver, IProfileService profileService, IExposureDataFactory exposureDataFactory)
                : base("Test.Camera", "Test ASCOM Camera", profileService, exposureDataFactory) {
                this.driver = driver;
            }

            protected override ICameraV4 GetInstance() {
                return driver;
            }
        }
    }
}
