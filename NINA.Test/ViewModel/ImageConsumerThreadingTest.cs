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
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.View;
using NINA.ViewModel.Imaging;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.View;
using Nito.AsyncEx;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NINA.Test.ViewModel {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class ImageConsumerThreadingTest {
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
        public void SnapImage_LargeFrame_KeepsReducedPreviewInsteadOfFrame() {
            var imagingMediator = new Mock<IImagingMediator>();
            using var sut = CreateSnapshotVM(imagingMediator.Object, Mock.Of<IImageSaveMediator>(), Mock.Of<IImageHistoryVM>());

            WeakReference frame = TakeSnapshotOfLargeFrame(imagingMediator, sut);
            CollectGarbage();

            sut.Image.PixelWidth.Should().Be(1000);
            sut.Image.PixelHeight.Should().Be(750);
            sut.Image.IsFrozen.Should().BeTrue();
            frame.IsAlive.Should().BeFalse("the subsample preview must not hold the frame until the next snapshot");
        }

        [TestCase("Gray16")]
        [TestCase("Rgb48")]
        [TestCase("Bgr24")]
        public void CreateReducedCopy_OnEndedThread_KeepsScaledPixelsAndReleasesThread(string format) {
            BitmapSource image = CreateImage(ParseFormat(format), 403, 301);
            const double Scale = 0.37;

            WeakReference dispatcher = RunOnEndedThread(() => AnchorableSnapshotVM.CreateReducedCopy(image, Scale), out BitmapSource copy);
            CollectGarbage();

            ShouldBeScaledImage(copy, image, Scale);
            dispatcher.IsAlive.Should().BeFalse("a worker thread must not leave a media context behind");
        }

        [Test]
        public void SnapImage_SmallFrame_ShowsFrameUnchanged() {
            var imagingMediator = new Mock<IImagingMediator>();
            BitmapSource frame = CreateImage(PixelFormats.Gray16, 1000, 700);
            SetupCapture(imagingMediator, frame);
            using var sut = CreateSnapshotVM(imagingMediator.Object, Mock.Of<IImageSaveMediator>(), Mock.Of<IImageHistoryVM>());

            TakeSnapshot(sut);

            sut.Image.Should().BeSameAs(frame);
        }

        [Test]
        public void StatisticsView_StatisticsStillCalculating_DoesNotBlockDispatcher() {
            EnsureViewResources();
            IImageStatistics statistics = Mock.Of<IImageStatistics>(x => x.Min == 12 && x.Max == 3456);
            var calculation = new TaskCompletionSource<IImageStatistics>(TaskCreationOptions.RunContinuationsAsynchronously);
            IImageData data = Mock.Of<IImageData>(x => x.Properties == new ImageProperties(8, 6, 16, false, 0, 0)
                && x.Statistics == new AsyncLazy<IImageStatistics>(() => calculation.Task)
                && x.StarDetectionAnalysis == new StarDetectionAnalysis());
            // Ends the wait when a binding blocks this thread
            using var release = new Timer(_ => calculation.TrySetResult(statistics), null, TimeSpan.FromSeconds(2), Timeout.InfiniteTimeSpan);

            var view = new AnchorableImageStatisticsView {
                DataContext = new { Statistics = AllImageStatistics.Create(data), ActiveProfile = profile, SettingsVisible = false }
            };
            application.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            calculation.Task.IsCompleted.Should().BeFalse("the dispatcher must not wait for the statistics");
            calculation.TrySetResult(statistics);
            PumpUntil(() => Texts(view).Contains("12") && Texts(view).Contains("3456"));
        }

        [TestCase("Gray16", 403, 301)]
        [TestCase("Gray16", 37, 23)]
        [TestCase("Rgb48", 641, 479)]
        [TestCase("Bgr24", 403, 301)]
        public void GetThumbnail_FromWorker_MatchesDispatcherResultWithoutDispatcher(string format, int width, int height) {
            BitmapSource image = CreateImage(ParseFormat(format), width, height);
            var sut = RenderedImage.Create(image, Mock.Of<IImageData>(), profileService, Mock.Of<IStarDetection>(), Mock.Of<IStarAnnotator>());

            Task<BitmapSource> thumbnailTask = Task.Run(() => sut.GetThumbnail());

            thumbnailTask.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue("the thumbnail must not need the dispatcher");
            ShouldBeScaledImage(thumbnailTask.Result, image, 300 / image.Width);
        }

        [Test]
        public void CreateThumbnail_OnEndedThread_ReleasesThread() {
            BitmapSource image = CreateImage(PixelFormats.Gray16, 403, 301);
            var createThumbnail = typeof(RenderedImage)
                .GetMethod("CreateThumbnail", BindingFlags.NonPublic | BindingFlags.Static)!
                .CreateDelegate<Func<BitmapSource, BitmapSource>>();

            WeakReference dispatcher = RunOnEndedThread(() => createThumbnail(image), out BitmapSource thumbnail);
            CollectGarbage();

            ShouldBeScaledImage(thumbnail, image, 300 / image.Width);
            dispatcher.IsAlive.Should().BeFalse("each plate solve can run on a new worker thread");
        }

        [Test]
        public void GetThumbnail_ImageOwnedByDispatcher_IsCreatedOnDispatcher() {
            BitmapSource image = CreateImage(PixelFormats.Gray16, 403, 301).Clone();
            var sut = RenderedImage.Create(image, Mock.Of<IImageData>(), profileService, Mock.Of<IStarDetection>(), Mock.Of<IStarAnnotator>());

            Task<BitmapSource> thumbnail = Task.Run(() => sut.GetThumbnail());
            PumpUntil(() => thumbnail.IsCompleted);

            ShouldBeScaledImage(thumbnail.Result, image, 300 / image.Width);
        }

        [Test]
        public void ImageView_RectangleAccessors_UseTheirOwnProperties() {
            EnsureViewResources();
            var view = new ImageView();

            view.RectangleOpacity = 0.25;
            view.RectangleFontSize = 18;

            view.GetValue(ImageView.RectangleOpacityProperty).Should().Be(0.25);
            view.GetValue(ImageView.RectangleFontSizeProperty).Should().Be(18);
            view.RectangleOpacity.Should().Be(0.25);
            view.RectangleFontSize.Should().Be(18);
            view.Opacity.Should().Be(1, "the view itself must stay opaque");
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

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference TakeSnapshotOfLargeFrame(Mock<IImagingMediator> imagingMediator, AnchorableSnapshotVM sut) {
            BitmapSource frame = CreateImage(PixelFormats.Gray16, 2000, 1500);
            SetupCapture(imagingMediator, frame);
            TakeSnapshot(sut);
            imagingMediator.Reset();
            imagingMediator.Invocations.Clear();

            return new WeakReference(frame);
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

        private static BitmapSource CreateImage(PixelFormat format, int width, int height) {
            int stride = (width * format.BitsPerPixel + 7) / 8;
            byte[] pixels = new byte[stride * height];
            new Random(1).NextBytes(pixels);
            BitmapSource image = BitmapSource.Create(width, height, 120, 96, format, null, pixels, stride);
            image.Freeze();

            return image;
        }

        private static PixelFormat ParseFormat(string format) {
            return (PixelFormat)new PixelFormatConverter().ConvertFromInvariantString(format)!;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference RunOnEndedThread(Func<BitmapSource> create, out BitmapSource image) {
            BitmapSource? created = null;
            WeakReference? dispatcher = null;
            var thread = new Thread(() => {
                created = create();
                dispatcher = new WeakReference(Dispatcher.FromThread(Thread.CurrentThread));
            });
            thread.Start();
            thread.Join();

            image = created!;
            return dispatcher!;
        }

        private static void ShouldBeScaledImage(BitmapSource actual, BitmapSource source, double scale) {
            var expected = new WriteableBitmap(new TransformedBitmap(source, new ScaleTransform(scale, scale)));

            actual.IsFrozen.Should().BeTrue();
            actual.Format.Should().Be(expected.Format);
            (actual.PixelWidth, actual.PixelHeight).Should().Be((expected.PixelWidth, expected.PixelHeight));
            (actual.DpiX, actual.DpiY).Should().Be((expected.DpiX, expected.DpiY));
            Pixels(actual).Should().Equal(Pixels(expected));
        }

        private static byte[] Pixels(BitmapSource image) {
            int stride = (image.PixelWidth * image.Format.BitsPerPixel + 7) / 8;
            byte[] pixels = new byte[stride * image.PixelHeight];
            image.CopyPixels(pixels, stride, 0);

            return pixels;
        }

        private static IEnumerable<string> Texts(DependencyObject parent) {
            foreach (DependencyObject child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>()) {
                if (child is TextBlock textBlock) {
                    yield return textBlock.Text;
                }

                foreach (string text in Texts(child)) {
                    yield return text;
                }
            }
        }

        private void EnsureViewResources() {
            foreach (string name in new[] { "ProfileService", "SVGDictionary", "Brushes", "Converters" }) {
                application.Resources.MergedDictionaries.Add(new ResourceDictionary {
                    Source = new Uri($"/NINA.WPF.Base;component/Resources/StaticResources/{name}.xaml", UriKind.Relative)
                });
            }
        }

        private static void CollectGarbage() {
            for (int i = 0; i < 3; i++) {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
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
