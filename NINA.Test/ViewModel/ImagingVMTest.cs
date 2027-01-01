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
using NINA.Core.Locale;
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
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace NINA.Test.ViewModel {

    [TestFixture]
    public class ImagingVMTest {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        private Mock<ICameraMediator> cameraMediator;
        private Mock<IImageControlVM> imageControl;
        private Mock<IApplicationStatusMediator> statusMediator;
        private ImagingVM sut;

        [SetUp]
        public void SetUp() {
            cameraMediator = new Mock<ICameraMediator>();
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
                Mock.Of<IGuiderMediator>(),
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

        [Test]
        public async Task CaptureAndPrepareImage_AnotherImagePreparedBeforeCallerResumes_ReturnsOwnImage() {
            IImageData ownData = Mock.Of<IImageData>();
            IImageData otherData = Mock.Of<IImageData>();
            IRenderedImage ownImage = SetupPreparedImage(ownData);
            IRenderedImage otherImage = SetupPreparedImage(otherData);
            SetupCapture(ownData);
            using var caller = new HoldingSynchronizationContext();

            Task<IRenderedImage> capture = caller.Run(() => sut.CaptureAndPrepareImage(
                CreateSequence(), new PrepareImageParameters(detectStars: false), CancellationToken.None, null));
            await caller.ContinuationPosted.WaitAsync(Timeout);
            (await sut.PrepareImage(otherData, new PrepareImageParameters(), CancellationToken.None)).Should().BeSameAs(otherImage);
            caller.Release();

            (await capture.WaitAsync(Timeout)).Should().BeSameAs(ownImage, "a plate solver must not receive the image of another caller");
        }

        [Test]
        public async Task CaptureAndPrepareImage_PreviousProcessingFails_StillReturnsOwnImage() {
            IImageData previousData = Mock.Of<IImageData>();
            var previousProcessing = new TaskCompletionSource<IRenderedImage>(TaskCreationOptions.RunContinuationsAsynchronously);
            imageControl
                .Setup(x => x.PrepareImage(previousData, It.IsAny<PrepareImageParameters>(), It.IsAny<CancellationToken>()))
                .Returns(previousProcessing.Task);
            IImageData ownData = Mock.Of<IImageData>();
            IRenderedImage ownImage = SetupPreparedImage(ownData);
            SetupCapture(ownData);
            var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            statusMediator
                .Setup(x => x.StatusUpdate(It.Is<ApplicationStatus>(status => status.Status == Loc.Instance["LblWaitForImageProcessing"])))
                .Callback(() => waiting.TrySetResult());

            Task<IRenderedImage> previous = sut.PrepareImage(previousData, new PrepareImageParameters(), CancellationToken.None);
            Task<IRenderedImage> capture = sut.CaptureAndPrepareImage(CreateSequence(), new PrepareImageParameters(), CancellationToken.None, null);
            await waiting.Task.WaitAsync(Timeout);
            previousProcessing.SetCanceled();

            (await capture.WaitAsync(Timeout)).Should().BeSameAs(ownImage, "the downloaded image does not depend on the previous one");
            previous.IsCanceled.Should().BeTrue();
        }

        [Test]
        public void DestroyImage_AfterProcessing_ReleasesPreparedImage() {
            WeakReference image = PrepareCollectibleImage();

            sut.DestroyImage();
            for (int i = 0; i < 3; i++) {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            image.IsAlive.Should().BeFalse("a destroyed image must not stay in memory until the next capture");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private WeakReference PrepareCollectibleImage() {
            Task<IRenderedImage>? prepared = Task.FromResult(Mock.Of<IRenderedImage>());
            imageControl
                .Setup(x => x.PrepareImage(It.IsAny<IImageData>(), It.IsAny<PrepareImageParameters>(), It.IsAny<CancellationToken>()))
                .Returns(() => Interlocked.Exchange(ref prepared, null)!);

            IRenderedImage image = sut.PrepareImage(Mock.Of<IImageData>(), new PrepareImageParameters(), CancellationToken.None).GetAwaiter().GetResult();
            imageControl.Invocations.Clear();

            return new WeakReference(image);
        }

        private IRenderedImage SetupPreparedImage(IImageData data) {
            IRenderedImage image = Mock.Of<IRenderedImage>(x => x.RawImageData == data);
            imageControl
                .Setup(x => x.PrepareImage(data, It.IsAny<PrepareImageParameters>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(image);

            return image;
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

        /// <summary>
        /// Stands in for a busy UI thread: continuations of the caller wait until they are released.
        /// </summary>
        private sealed class HoldingSynchronizationContext : SynchronizationContext, IDisposable {
            private readonly TaskCompletionSource posted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly BlockingCollection<Action> pending = new BlockingCollection<Action>();

            public Task ContinuationPosted => posted.Task;

            public override void Post(SendOrPostCallback callback, object? state) {
                pending.Add(() => callback(state));
                posted.TrySetResult();
            }

            public T Run<T>(Func<T> action) {
                SynchronizationContext? previous = Current;
                SetSynchronizationContext(this);
                try {
                    return action();
                } finally {
                    SetSynchronizationContext(previous);
                }
            }

            public void Release() {
                _ = Task.Run(() => {
                    foreach (Action continuation in pending.GetConsumingEnumerable()) {
                        continuation();
                    }
                });
            }

            public void Dispose() {
                // Ends the loop in Release
                pending.CompleteAdding();
            }
        }
    }
}
