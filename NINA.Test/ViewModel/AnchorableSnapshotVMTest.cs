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
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.ViewModel.ImageHistory;
using NINA.ViewModel.Imaging;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using Nito.AsyncEx;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NINA.Test.ViewModel {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class AnchorableSnapshotVMTest {
        private Application application;
        private NINA.Profile.Profile profile;
        private IProfileService profileService;

        [SetUp]
        public void SetUp() {
            application = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            application.Dispatcher.CheckAccess().Should().BeTrue();
            profile = new NINA.Profile.Profile();
            profileService = Mock.Of<IProfileService>(x => x.ActiveProfile == profile);
        }

        [TearDown]
        public void TearDown() {
            profile.Dispose();
        }

        [Test]
        public void SnapImage_SavedBeforeEnqueueReturns_HistoryPointGetsSavedProperties() {
            profile.SnapShotControlSettings.Save = true;
            var saveMediator = new Mock<IImageSaveMediator>();
            var history = new ImageHistoryVM(profileService, saveMediator.Object);
            saveMediator
                .Setup(x => x.Enqueue(It.IsAny<IImageData>(), It.IsAny<Task<IRenderedImage>>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<CancellationToken>()))
                .Returns((IImageData data, Task<IRenderedImage> _, IProgress<ApplicationStatus> _, CancellationToken _) => {
                    saveMediator.Raise(x => x.ImageSaved += null, CreateImageSavedArgs(data.MetaData.Image.Id, "L"));
                    return Task.CompletedTask;
                });
            var imagingMediator = new Mock<IImagingMediator>();
            SetupCapture(imagingMediator, CreateImage(PixelFormats.Gray16, 8, 6));
            using var sut = CreateSnapshotVM(imagingMediator.Object, saveMediator.Object, history);

            TakeSnapshot(sut);

            var point = history.ObservableImageHistory.Should().ContainSingle("the saved snapshot belongs into the image history").Subject;
            point.Filter.Should().Be("L");
            point.Mean.Should().Be(42);
            history.ImageHistory.Should().Equal(point);
        }

        [Test]
        public void AppendImageProperties_FromWorker_PublishesInOrderWithOneDispatcherCall() {
            var sut = new ImageHistoryVM(profileService, Mock.Of<IImageSaveMediator>());
            sut.Add(1, CaptureSequence.ImageTypes.LIGHT);
            var published = new List<string>();
            sut.ObservableImageHistory.CollectionChanged += (_, _) => published.Add($"history {sut.ObservableImageHistory[0].Filter}");
            sut.FilterList.CollectionChanged += (_, _) => published.Add($"filter {sut.FilterList[^1]}");
            sut.ObservableImageHistoryView.CollectionChanged += (_, _) => published.Add($"view {sut.ObservableImageHistoryView[0].Index}");
            int dispatcherThread = Environment.CurrentManagedThreadId;
            int dispatcherCalls = 0;
            DispatcherHookEventHandler countCalls = (_, _) => {
                if (Environment.CurrentManagedThreadId != dispatcherThread) {
                    Interlocked.Increment(ref dispatcherCalls);
                }
            };

            application.Dispatcher.Hooks.OperationPosted += countCalls;
            try {
                int visibleAfterAppend = 0;
                Task append = Task.Run(() => {
                    sut.AppendImageProperties(CreateImageSavedArgs(1, "L"));
                    visibleAfterAppend = sut.ObservableImageHistoryView.Count;
                });
                PumpUntil(() => append.IsCompleted);
                append.GetAwaiter().GetResult();

                visibleAfterAppend.Should().Be(1, "later image saved handlers read the updated history");
            } finally {
                application.Dispatcher.Hooks.OperationPosted -= countCalls;
            }

            published.Should().Equal("history L", "filter L", "view 1");
            dispatcherCalls.Should().Be(1);
        }

        private AnchorableSnapshotVM CreateSnapshotVM(
            IImagingMediator imagingMediator,
            IImageSaveMediator saveMediator,
            IImageHistoryVM history) {
            return new AnchorableSnapshotVM(profileService, imagingMediator, Mock.Of<ICameraMediator>(), Mock.Of<IApplicationStatusMediator>(),
                saveMediator, history, Mock.Of<IFilterWheelMediator>());
        }

        private static void TakeSnapshot(AnchorableSnapshotVM sut) {
            Task<bool> snapshot = sut.SnapImage(Mock.Of<IProgress<ApplicationStatus>>());
            PumpUntil(() => snapshot.IsCompleted);
            snapshot.Result.Should().BeTrue();
        }

        private static void SetupCapture(Mock<IImagingMediator> imagingMediator, BitmapSource frame) {
            IImageStatistics statistics = Mock.Of<IImageStatistics>(x => x.Mean == 42);
            IImageData data = Mock.Of<IImageData>(x => x.MetaData == new ImageMetaData { Image = new ImageParameter { Id = 7 } }
                && x.Statistics == new AsyncLazy<IImageStatistics>(() => Task.FromResult(statistics)));
            IExposureData exposure = Mock.Of<IExposureData>(x =>
                x.ToImageData(It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<CancellationToken>()) == Task.FromResult(data));
            imagingMediator
                .Setup(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()))
                .ReturnsAsync(exposure);
            imagingMediator
                .Setup(x => x.PrepareImage(data, It.IsAny<PrepareImageParameters>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Mock.Of<IRenderedImage>(x => x.Image == frame));
        }

        private static ImageSavedEventArgs CreateImageSavedArgs(int id, string filter) {
            return new ImageSavedEventArgs {
                Filter = filter,
                MetaData = new ImageMetaData { Image = new ImageParameter { Id = id } }
            };
        }

        private static BitmapSource CreateImage(PixelFormat format, int width, int height) {
            int stride = (width * format.BitsPerPixel + 7) / 8;
            byte[] pixels = new byte[stride * height];
            new Random(1).NextBytes(pixels);
            BitmapSource image = BitmapSource.Create(width, height, 120, 96, format, null, pixels, stride);
            image.Freeze();

            return image;
        }

        private static void PumpUntil(Func<bool> completed) {
            Stopwatch timeout = Stopwatch.StartNew();
            while (!completed()) {
                if (timeout.Elapsed > TimeSpan.FromSeconds(10)) {
                    throw new TimeoutException("The image consumer did not complete.");
                }

                DispatcherFrame frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
        }
    }
}
