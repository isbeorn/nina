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
using NINA.Equipment.Interfaces.Mediator;
using NINA.Image.ImageAnalysis;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.Test.Image.ImageAnalysis;
using NINA.ViewModel;
using NINA.WPF.Base.Interfaces.Mediator;
using NUnit.Framework;
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NINA.Test.ViewModel {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class ThumbnailVMTest {
        private Mock<IImageSaveMediator> saveMediator = null!;
        private ThumbnailVM sut = null!;

        [OneTimeSetUp]
        public void LoadNotificationResources() {
            Application application = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            // The window of an error notification opens once the dispatcher runs, which can be in a later test than the error
            foreach (string name in new[] { "SVGDictionary", "Converters" }) {
                application.Resources.MergedDictionaries.Add(new ResourceDictionary {
                    Source = new Uri($"/NINA.WPF.Base;component/Resources/StaticResources/{name}.xaml", UriKind.Relative)
                });
            }
        }

        [SetUp]
        public void SetUp() {
            saveMediator = new Mock<IImageSaveMediator>();
            sut = new ThumbnailVM(Mock.Of<IProfileService>(), Mock.Of<IImagingMediator>(), saveMediator.Object, Mock.Of<IImageDataFactory>());
        }

        [Test]
        public void ImageSaved_Frame_LooksLikeTheRenderedThumbnail([Values(false, true)] bool color, [Values(false, true)] bool isShown) {
            CheckThumbnail(CreateFrame(1000, 667, 96, color), isShown);
            CheckThumbnail(CreateFrame(2611, 1743, 96, color), isShown);
        }

        [Test]
        public void ImageSaved_SmallFrame_LooksLikeTheRenderedThumbnail([Values(false, true)] bool color) {
            CheckThumbnail(CreateFrame(601, 401, 72, color), isShown: false);
        }

        [Test]
        public void ImageSaved_HiddenFrame_CreatesNoDisplayCopy([Values(false, true)] bool color) {
            BitmapSource frame = CreateFrame(1000, 667, 96, color);

            RaiseImageSaved(frame, 0);
            PumpUntil(() => sut.Thumbnails.Count == 1);

            DisplayBitmap.IsCopyExpected(frame).Should().BeFalse("nobody looks at the full frame");
        }

        [Test]
        public void ImageSaved_LargeFrameBeforeSmallFrames_KeepsSaveOrder() {
            BitmapSource large = CreateFrame(6000, 4000, 96, color: true);
            BitmapSource small = CreateFrame(200, 100, 96, color: false);

            for (int index = 0; index < 20; index++) {
                RaiseImageSaved(index % 5 == 0 ? large : small, index);
            }

            PumpUntil(() => sut.Thumbnails.Count == 20);

            sut.Thumbnails.Select(x => x.Duration).Should().Equal(Enumerable.Range(0, 20).Select(x => (double)x));
            sut.SelectedThumbnail.Duration.Should().Be(19);
        }

        [Test]
        public void ImageSaved_UnfrozenImageOfTheDispatcher_AddsFrozenThumbnail() {
            BitmapSource unfrozen = CreateFrame(400, 200, 96, color: false).Clone();
            unfrozen.IsFrozen.Should().BeFalse();

            RaiseImageSaved(unfrozen, 0);
            PumpUntil(() => sut.Thumbnails.Count == 1);

            sut.SelectedThumbnail.ThumbnailImage.IsFrozen.Should().BeTrue();
            sut.SelectedThumbnail.ThumbnailImage.PixelWidth.Should().Be(100);
        }

        [Test]
        public void ImageSaved_ThumbnailCannotBeCreated_ContinuesWithNextImage() {
            var unreadable = new DisplayBitmapTest.FailingBitmap(failures: int.MaxValue);
            unreadable.Freeze();

            RaiseImageSaved(unreadable, 0);
            RaiseImageSaved(CreateFrame(400, 200, 96, color: false), 1);
            PumpUntil(() => sut.Thumbnails.Count == 1);

            sut.SelectedThumbnail.Duration.Should().Be(1);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ImageSaved_ReleasedFrame_IsNotKeptAliveByItsThumbnail(bool color) {
            WeakReference frame = RaiseImageSavedForTemporaryFrame(color);
            PumpUntil(() => sut.Thumbnails.Count == 1);

            for (int i = 0; i < 3 && frame.IsAlive; i++) {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                PumpUntil(() => true);
            }

            frame.IsAlive.Should().BeFalse("fifty thumbnails must not hold fifty full frames");
            sut.SelectedThumbnail.ThumbnailImage.PixelWidth.Should().Be(100);
        }

        /// <summary>
        /// Every bitmap creates a dispatcher for its thread, which is collected with the thread. Visuals, RenderTargetBitmap and
        /// WriteableBitmap also register a media context, which keeps the dispatcher and its handles until the application exits.
        /// </summary>
        [Test]
        public void BackgroundCreation_EndedThread_KeepsNoDispatcher([Values(false, true)] bool color) {
            BitmapSource frame = CreateFrame(1000, 667, 96, color);
            WeakReference control = RunOnTemporaryThread(() => new WriteableBitmap(frame));
            WeakReference thumbnail = RunOnTemporaryThread(() => ThumbnailVM.CreateResizedImage(frame, 100, 66));
            WeakReference displayCopy = RunOnTemporaryThread(() => DisplayBitmap.Get(CreateFrame(1000, 667, 96, color)));

            for (int i = 0; i < 3; i++) {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            control.IsAlive.Should().BeTrue("the check must detect a media context");
            thumbnail.IsAlive.Should().BeFalse();
            displayCopy.IsAlive.Should().BeFalse();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference RunOnTemporaryThread(Func<BitmapSource> create) {
            WeakReference? dispatcher = null;
            bool hasDispatcher = false;
            var thread = new Thread(() => {
                create();
                // A collection can already reclaim the dispatcher right after the end of its thread.
                dispatcher = new WeakReference(Dispatcher.FromThread(Thread.CurrentThread));
                hasDispatcher = dispatcher.IsAlive;
            });
            thread.Start();
            thread.Join();

            hasDispatcher.Should().BeTrue();
            return dispatcher!;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private WeakReference RaiseImageSavedForTemporaryFrame(bool color) {
            BitmapSource frame = CreateFrame(1000, 667, 96, color);
            // A mock remembers the arguments of its invocations, so the event is not raised through the shared one.
            var temporaryMediator = new Mock<IImageSaveMediator>();
            sut = new ThumbnailVM(Mock.Of<IProfileService>(), Mock.Of<IImagingMediator>(), temporaryMediator.Object, Mock.Of<IImageDataFactory>());
            RaiseImageSaved(temporaryMediator, frame, 0);
            return new WeakReference(frame);
        }

        private void RaiseImageSaved(BitmapSource image, int index) {
            RaiseImageSaved(saveMediator, image, index);
        }

        private static void RaiseImageSaved(Mock<IImageSaveMediator> mediator, BitmapSource image, int index) {
            var args = new ImageSavedEventArgs { Image = image, PathToImage = new Uri($"C:\\frame-{index}.fits"), Duration = index };
            Task.Run(() => mediator.Raise(x => x.ImageSaved += null, args)).GetAwaiter().GetResult();
        }

        private void CheckThumbnail(BitmapSource frame, bool isShown) {
            if (isShown) {
                DisplayBitmap.Get(frame);
            }

            sut.Thumbnails.Clear();
            RaiseImageSaved(frame, 0);
            PumpUntil(() => sut.Thumbnails.Count == 1);

            BitmapSource expected = RenderThumbnail(frame);
            BitmapSource actual = sut.SelectedThumbnail.ThumbnailImage;
            actual.PixelWidth.Should().Be(expected.PixelWidth);
            actual.PixelHeight.Should().Be(expected.PixelHeight);
            actual.DpiX.Should().Be(expected.DpiX);
            actual.Format.Should().Be(expected.Format);
            int[] differences = Pixels(actual).Zip(Pixels(expected), (a, e) => Math.Abs(a - e)).ToArray();
            differences.Max().Should().BeLessThanOrEqualTo(8);
            differences.Average().Should().BeLessThan(0.5);
        }

        /// <summary>
        /// The thumbnail as WPF renders it, which is how thumbnails were created before.
        /// </summary>
        private static BitmapSource RenderThumbnail(BitmapSource source) {
            double factor = 100 / source.Width;
            int width = (int)(source.Width * factor);
            int height = (int)(source.Height * factor);
            var group = new DrawingGroup();
            RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.HighQuality);
            group.Children.Add(new ImageDrawing(source, new Rect(0, 0, width, height)));
            var visual = new DrawingVisual();
            using (DrawingContext context = visual.RenderOpen()) {
                context.DrawDrawing(group);
            }

            var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Default);
            target.Render(visual);
            return target;
        }

        private static BitmapSource CreateFrame(int width, int height, double dpi, bool color) {
            var random = new Random(width);
            int channels = color ? 3 : 1;
            var pixels = new ushort[width * height * channels];
            for (int i = 0; i < pixels.Length; i++) {
                int background = 6000 + 40000 * (i / channels % width) / width;
                pixels[i] = (ushort)Math.Min(ushort.MaxValue, background + random.Next(3000) + (random.Next(500) == 0 ? 30000 : 0));
            }

            BitmapSource frame = BitmapSource.Create(
                width, height, dpi, dpi, color ? PixelFormats.Rgb48 : PixelFormats.Gray16, null, pixels, width * channels * 2);
            frame.Freeze();
            return frame;
        }

        private static byte[] Pixels(BitmapSource image) {
            int stride = image.PixelWidth * 4;
            var pixels = new byte[stride * image.PixelHeight];
            image.CopyPixels(pixels, stride, 0);
            return pixels;
        }

        private static void PumpUntil(Func<bool> completed) {
            Stopwatch timeout = Stopwatch.StartNew();
            do {
                if (timeout.Elapsed > TimeSpan.FromSeconds(20)) {
                    throw new TimeoutException("The thumbnail was not added.");
                }

                DispatcherFrame frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            } while (!completed());
        }
    }
}
