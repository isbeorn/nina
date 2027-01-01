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
using NINA.Core.Utility;
using NINA.Core.Utility.ColorSchema;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.ViewModel;
using NINA.WPF.Base.Interfaces.Mediator;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    public class ImageControlVMPreviewTest {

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

        [Test]
        public void PrepareImageCommand_AfterFailedReprocess_ProcessesAgain() {
            using ImageControlVM sut = CreateImageControl(autoStretch: false);
            BitmapSource expected = CreateImage();
            var original = new Mock<IRenderedImage>();
            original.SetupSequence(x => x.ReRender())
                .Throws(new InvalidOperationException("Rendering failed"))
                .Returns(CreateRenderedImage(expected).Object);
            sut.RenderedImage = original.Object;

            Reprocess(sut);
            sut.PrepareImageCommand.Execution.IsFaulted.Should().BeTrue();
            Reprocess(sut);

            sut.PrepareImageCommand.Execution.IsSuccessfullyCompleted.Should().BeTrue();
            sut.Image.Should().BeSameAs(expected);
        }

        [Test]
        public void PrepareImage_DuringManualReprocess_KeepsNewFrame() {
            using ImageControlVM sut = CreateImageControl(autoStretch: true);
            var stretchStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var oldStretch = new TaskCompletionSource<IRenderedImage>(TaskCreationOptions.RunContinuationsAsynchronously);
            var oldRerendered = CreateRenderedImage(CreateImage());
            oldRerendered.Setup(x => x.Stretch(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<bool>()))
                .Callback(() => stretchStarted.TrySetResult())
                .Returns(oldStretch.Task);
            var oldFrame = new Mock<IRenderedImage>();
            oldFrame.Setup(x => x.ReRender()).Returns(oldRerendered.Object);
            sut.RenderedImage = oldFrame.Object;
            BitmapSource newPixels = CreateImage();
            IRenderedImage newStretched = CreateRenderedImage(newPixels).Object;

            Task reprocess = StartReprocess(sut);
            PumpUntil(() => stretchStarted.Task.IsCompleted);
            Task newFrame = Task.Run(() => sut.PrepareImage(
                CreateImageData(Task.FromResult(newStretched)), new PrepareImageParameters(), CancellationToken.None));
            PumpFor(TimeSpan.FromMilliseconds(200));
            oldStretch.SetResult(CreateRenderedImage(CreateImage()).Object);
            PumpUntil(() => reprocess.IsCompleted && newFrame.IsCompleted);

            newFrame.IsCompletedSuccessfully.Should().BeTrue();
            sut.RenderedImage.Should().BeSameAs(newStretched);
            sut.Image.Should().BeSameAs(newPixels, "an older frame must not replace the one that arrived last");
        }

        [Test]
        public void PrepareImageCommand_DuringNewFrame_ReprocessesNewFrame() {
            using ImageControlVM sut = CreateImageControl(autoStretch: true);
            BitmapSource expected = CreateImage();
            var oldFrame = new Mock<IRenderedImage>();
            oldFrame.Setup(x => x.ReRender()).Returns(CreateRenderedImage(CreateImage()).Object);
            sut.RenderedImage = oldFrame.Object;
            var newStretched = CreateRenderedImage(CreateImage());
            newStretched.Setup(x => x.ReRender()).Returns(CreateRenderedImage(expected).Object);
            var newStretch = new TaskCompletionSource<IRenderedImage>(TaskCreationOptions.RunContinuationsAsynchronously);

            Task newFrame = Task.Run(() => sut.PrepareImage(CreateImageData(newStretch.Task), new PrepareImageParameters(), CancellationToken.None));
            PumpUntil(() => ImageControlVM.ss.CurrentCount == 0);
            Task reprocess = StartReprocess(sut);
            PumpFor(TimeSpan.FromMilliseconds(200));
            newStretch.SetResult(newStretched.Object);
            PumpUntil(() => reprocess.IsCompleted && newFrame.IsCompleted);

            sut.PrepareImageCommand.Execution.IsSuccessfullyCompleted.Should().BeTrue();
            sut.Image.Should().BeSameAs(expected);
            oldFrame.Verify(x => x.ReRender(), Times.Never);
        }

        [Test]
        public void InspectAberrationCommand_NewFrameBeforeMosaicIsShown_KeepsNewestMosaic() {
            using ImageControlVM sut = CreateImageControl(autoStretch: false);
            sut.RenderedImage = CreateRenderedImage(CreateImage(800, 800, gray: 0)).Object;
            sut.ShowAberration = true;

            Task mosaic = StartCommand(() => sut.InspectAberrationCommand.ExecuteAsync(null));
            Task newFrame = Task.Run(() => sut.PrepareImage(
                CreateImageData(CreateImage(800, 800, gray: ushort.MaxValue)), new PrepareImageParameters(), CancellationToken.None));
            // The dispatcher is busy meanwhile, so that the older mosaic cannot be shown before the new frame.
            newFrame.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue("saving can wait for this frame while the dispatcher is blocked");
            PumpUntil(() => mosaic.IsCompleted);

            FirstPixel(sut.Image).Should().Be(byte.MaxValue, "the mosaic of an older frame must not replace the newest one");
        }

        [Test]
        public void PrepareImage_AberrationViewAndFrameTooSmallForMosaic_ShowsFrame() {
            using ImageControlVM sut = CreateImageControl(autoStretch: false);
            sut.ShowAberration = true;
            BitmapSource small = CreateImage(779, 780, gray: 0);

            Prepare(sut, CreateImage(780, 780, gray: 0));
            sut.Image.Format.Should().Be(PixelFormats.Pbgra32, "a large frame is shown as mosaic");
            Prepare(sut, small);

            sut.Image.Should().BeSameAs(small);
        }

        [Test]
        public void BahtinovRectangle_ChangedDuringAnalysis_ShowsOnlyTheNewestSelection() {
            using ImageControlVM sut = CreateImageControl(autoStretch: false);
            List<int> published = RecordAnalyzedWidths(sut);
            sut.Image = CreateImage(1600, 1600, gray: 0);
            sut.BahtinovRectangle.Width = 1200;
            sut.BahtinovRectangle.Height = 1200;

            sut.ShowBahtinovAnalyzer = true;
            sut.BahtinovRectangle.Height = 200;
            sut.BahtinovRectangle.Width = 400;
            sut.BahtinovRectangle.Width = 300;

            published.Should().BeEmpty("the dispatcher must not wait for the analysis");
            PumpUntil(() => published.Count > 0);
            PumpFor(TimeSpan.FromMilliseconds(200));
            published.Should().Equal(300);
        }

        [Test]
        public void ShowBahtinovAnalyzer_DisabledDuringAnalysis_DiscardsTheResult() {
            using ImageControlVM sut = CreateImageControl(autoStretch: false);
            List<int> published = RecordAnalyzedWidths(sut);
            sut.Image = CreateImage(1600, 1600, gray: 0);
            sut.BahtinovRectangle.Width = 1000;
            sut.BahtinovRectangle.Height = 1000;

            sut.ShowBahtinovAnalyzer = true;
            sut.ShowBahtinovAnalyzer = false;
            PumpFor(TimeSpan.FromSeconds(1.5));

            published.Should().BeEmpty();
        }

        [Test]
        public void PrepareImage_BahtinovAnalyzerShown_AnalyzesTheNewFrame() {
            using ImageControlVM sut = CreateImageControl(autoStretch: false);
            List<int> published = RecordAnalyzedWidths(sut);
            sut.ShowBahtinovAnalyzer = true;

            Prepare(sut, CreateImage(400, 400, gray: 0));

            published.Should().Equal(200);
        }

        [Test]
        public void BahtinovRectangle_AnalyzerEnabledBeforeFirstImage_IsStillKeptInsideImage() {
            using ImageControlVM sut = CreateImageControl(autoStretch: false);
            sut.IsLiveViewEnabled = true;
            sut.ShowBahtinovAnalyzer = true;
            sut.Image = CreateImage();

            sut.BahtinovRectangle.Width = 5000;

            sut.BahtinovRectangle.Width.Should().Be(320);
        }

        private static ImageControlVM CreateImageControl(bool autoStretch) {
            var profile = new Mock<IProfile>();
            profile.SetupGet(x => x.ImageSettings).Returns(new ImageSettings { AutoStretch = autoStretch, DetectStars = false });
            profile.SetupGet(x => x.ColorSchemaSettings).Returns(Mock.Of<IColorSchemaSettings>(x => x.ColorSchema == new ColorSchema()));
            var profileService = new Mock<IProfileService>();
            profileService.SetupGet(x => x.ActiveProfile).Returns(profile.Object);

            return new ImageControlVM(
                profileService.Object,
                Mock.Of<ICameraMediator>(),
                Mock.Of<ITelescopeMediator>(),
                Mock.Of<IImagingMediator>(),
                Mock.Of<IApplicationStatusMediator>());
        }

        /// <summary>
        /// A rendered image that stretches to itself unless the test replaces the setup.
        /// </summary>
        private static Mock<IRenderedImage> CreateRenderedImage(BitmapSource pixels) {
            var rawData = new Mock<IImageData>();
            rawData.SetupGet(x => x.Properties).Returns(new ImageProperties(pixels.PixelWidth, pixels.PixelHeight, 16, false, 0, 0));
            var rendered = new Mock<IRenderedImage>();
            rendered.SetupGet(x => x.RawImageData).Returns(rawData.Object);
            rendered.SetupGet(x => x.Image).Returns(pixels);
            rendered.Setup(x => x.Stretch(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<bool>()))
                .Returns(() => Task.FromResult(rendered.Object));
            return rendered;
        }

        private static IImageData CreateImageData(Task<IRenderedImage> stretched) {
            var rendered = CreateRenderedImage(CreateImage());
            rendered.Setup(x => x.Stretch(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<bool>())).Returns(stretched);
            var data = new Mock<IImageData>();
            data.SetupGet(x => x.Properties).Returns(new ImageProperties(400, 200, 16, false, 0, 0));
            data.Setup(x => x.RenderImage()).Returns(rendered.Object);
            return data.Object;
        }

        private static IImageData CreateImageData(BitmapSource pixels) {
            var data = new Mock<IImageData>();
            data.SetupGet(x => x.Properties).Returns(new ImageProperties(pixels.PixelWidth, pixels.PixelHeight, 16, false, 0, 0));
            data.Setup(x => x.RenderImage()).Returns(CreateRenderedImage(pixels).Object);
            return data.Object;
        }

        private static BitmapSource CreateImage() {
            return CreateImage(400, 200, gray: 0);
        }

        private static BitmapSource CreateImage(int width, int height, ushort gray) {
            var pixels = new ushort[width * height];
            Array.Fill(pixels, gray);
            BitmapSource image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Gray16, null, pixels, width * sizeof(ushort));
            image.Freeze();
            return image;
        }

        private static byte FirstPixel(BitmapSource image) {
            var pixel = new byte[4];
            image.CopyPixels(new Int32Rect(0, 0, 1, 1), pixel, 4, 0);
            return pixel[0];
        }

        private static List<int> RecordAnalyzedWidths(ImageControlVM imageControl) {
            var widths = new List<int>();
            imageControl.PropertyChanged += (_, e) => {
                if (e.PropertyName == nameof(ImageControlVM.BahtinovImage)) {
                    widths.Add(imageControl.BahtinovImage.Image.PixelWidth);
                }
            };
            return widths;
        }

        private static void Prepare(ImageControlVM imageControl, BitmapSource pixels) {
            Task prepare = Task.Run(() => imageControl.PrepareImage(CreateImageData(pixels), new PrepareImageParameters(), CancellationToken.None));
            PumpUntil(() => prepare.IsCompleted);
            prepare.GetAwaiter().GetResult();
        }

        private static Task StartReprocess(ImageControlVM imageControl) {
            return StartCommand(() => imageControl.PrepareImageCommand.ExecuteAsync(null));
        }

        private static Task StartCommand(Func<Task> execute) {
            return Dispatcher.CurrentDispatcher.Invoke(execute);
        }

        private static void Reprocess(ImageControlVM imageControl) {
            Task command = StartReprocess(imageControl);
            PumpUntil(() => command.IsCompleted);
            command.GetAwaiter().GetResult();
        }

        private static void PumpFor(TimeSpan duration) {
            Stopwatch elapsed = Stopwatch.StartNew();
            PumpUntil(() => elapsed.Elapsed > duration);
        }

        private static void PumpUntil(Func<bool> completed) {
            Stopwatch timeout = Stopwatch.StartNew();
            while (!completed()) {
                if (timeout.Elapsed > TimeSpan.FromSeconds(10)) {
                    throw new TimeoutException("The preview operation did not complete.");
                }

                DispatcherFrame frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
        }
    }
}
