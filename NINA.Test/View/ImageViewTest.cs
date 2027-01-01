#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using CommunityToolkit.Mvvm.ComponentModel;
using FluentAssertions;
using NINA.Image.ImageAnalysis;
using NINA.Test.Image.ImageAnalysis;
using NINA.WPF.Base.View;
using NUnit.Framework;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WpfImage = System.Windows.Controls.Image;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public partial class ImageViewTest {
        private HwndSource host = null!;
        private ImageView sut = null!;
        private WpfImage shown = null!;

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
            foreach (string brush in new[] { "BackgroundBrush", "ButtonForegroundBrush", "ButtonForegroundDisabledBrush" }) {
                Application.Current.Resources[brush] = Brushes.Gray;
            }

            sut = new ImageView();
            shown = (WpfImage)sut.FindName("PART_Image");
            // The native window stays hidden. WPF still treats its content as visible.
            host = new HwndSource(new HwndSourceParameters(nameof(ImageViewTest), 600, 500) { WindowStyle = 0 }) { RootVisual = sut };
            Pump();
            sut.IsVisible.Should().BeTrue();
        }

        [TearDown]
        public void TearDown() {
            host.Dispose();
        }

        [Test]
        public void Image_FrameThatWpfWouldConvert_IsShownAsCopyWithTheSameColors([Values(0, 1, 2)] int formatIndex) {
            PixelFormat format = new[] { PixelFormats.Gray16, PixelFormats.Rgb48, PixelFormats.Bgr24 }[formatIndex];
            BitmapSource frame = CreateFrame(301, 203, format, 1);

            sut.Image = frame;
            shown.Source.Should().BeNull("the copy is not created on the dispatcher");
            PumpUntil(() => shown.Source != null);

            var copy = (BitmapSource)shown.Source;
            sut.Image.Should().BeSameAs(frame);
            copy.IsFrozen.Should().BeTrue();
            copy.Format.Should().Be(format == PixelFormats.Gray16 ? PixelFormats.Gray8 : PixelFormats.Bgr32);
            copy.DpiX.Should().Be(frame.DpiX);
            copy.DpiY.Should().Be(frame.DpiY);
            copy.PixelWidth.Should().Be(301);
            copy.PixelHeight.Should().Be(203);
            Bgr32Pixels(copy).Should().Equal(Bgr32Pixels(frame));
        }

        [Test]
        public void DisplayBitmap_EveryGrayLevel_EqualsTheConversionOfWpf() {
            var levels = new ushort[65536];
            for (int level = 0; level < levels.Length; level++) {
                levels[level] = (ushort)level;
            }

            // Several strips, and rows that need padding.
            BitmapSource image = BitmapSource.Create(31, 2114, 96, 96, PixelFormats.Gray16, null, levels, 62);
            image.Freeze();

            Bgr32Pixels(DisplayBitmap.Get(image)).Should().Equal(Bgr32Pixels(image));
        }

        [Test]
        public void DisplayBitmap_EveryColorLevel_EqualsTheConversionOfWpf([Values(31, 32, 33, 34)] int width) {
            var samples = new ushort[width * 3 * 2200];
            for (int i = 0; i < samples.Length; i++) {
                // Each channel gets every level
                samples[i] = (ushort)((i / 3 * (i % 3 + 1)) + (i % 3 * 1000));
            }

            BitmapSource image = BitmapSource.Create(width, 2200, 96, 96, PixelFormats.Rgb48, null, samples, width * 6);
            image.Freeze();

            Bgr32Pixels(DisplayBitmap.Get(image)).Should().Equal(Bgr32Pixels(image));
        }

        [Test]
        public void Image_FormatThatWpfComposes_IsShownAtOnce() {
            BitmapSource frame = CreateFrame(30, 20, PixelFormats.Bgra32, 1);

            sut.Image = frame;

            shown.Source.Should().BeSameAs(frame);
        }

        [Test]
        public void Image_Unfrozen_IsShownAtOnce() {
            BitmapSource frame = CreateFrame(30, 20, PixelFormats.Gray16, 1).Clone();

            sut.Image = frame;

            shown.Source.Should().BeSameAs(frame);
        }

        [Test]
        public void Image_ClearedWhileCopyIsCreated_StaysCleared() {
            sut.Image = CreateFrame(1500, 1000, PixelFormats.Gray16, 1);
            sut.Image = null;

            PumpFor(TimeSpan.FromMilliseconds(300));

            shown.Source.Should().BeNull();
        }

        [Test]
        public void Image_ReplacedByDirectlyShownImageWhileCopyIsCreated_KeepsNewerImage() {
            BitmapSource newer = CreateFrame(30, 20, PixelFormats.Bgra32, 1);
            sut.Image = CreateFrame(1500, 1000, PixelFormats.Gray16, 1);
            sut.Image = newer;

            PumpFor(TimeSpan.FromMilliseconds(300));

            shown.Source.Should().BeSameAs(newer);
        }

        [Test]
        public void Image_FastFrames_EndsWithLastFrameWithoutBlinkingOrGoingBack() {
            var sources = new List<ImageSource>();
            var descriptor = DependencyPropertyDescriptor.FromProperty(WpfImage.SourceProperty, typeof(WpfImage));
            EventHandler record = (_, _) => sources.Add(shown.Source);
            descriptor.AddValueChanged(shown, record);

            // The width identifies the frame.
            for (int index = 0; index < 30; index++) {
                sut.Image = CreateFrame(1000 + index, 700, PixelFormats.Gray16, index);
                Pump();
            }

            PumpUntil(() => ((BitmapSource?)shown.Source)?.PixelWidth == 1029);
            PumpFor(TimeSpan.FromMilliseconds(200));
            descriptor.RemoveValueChanged(shown, record);

            sources.Should().NotContainNulls();
            sources.ConvertAll(x => ((BitmapSource)x).PixelWidth).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
            ((BitmapSource)shown.Source).PixelWidth.Should().Be(1029);
        }

        [Test]
        public void Image_NewFrameOfSameSize_KeepsZoomAndScrollPosition() {
            sut.Image = CreateFrame(1500, 1000, PixelFormats.Gray16, 1);
            PumpUntil(() => shown.Source != null);
            var scale = (ScaleTransform)sut.FindName("PART_ScaleTransform");
            var scroll = (System.Windows.Controls.ScrollViewer)sut.PART_ScrollViewerBinding;
            scale.ScaleX = scale.ScaleY = 1;
            Pump();
            scroll.ScrollToHorizontalOffset(200);
            scroll.ScrollToVerticalOffset(100);
            Pump();
            ImageSource first = shown.Source;

            sut.Image = CreateFrame(1500, 1000, PixelFormats.Gray16, 2);
            PumpUntil(() => shown.Source != first);
            Pump();

            scale.ScaleX.Should().Be(1);
            scroll.HorizontalOffset.Should().Be(200);
            scroll.VerticalOffset.Should().Be(100);
        }

        [Test]
        public void ImageControlView_FrameSizeChanges_CrosshairAlwaysFitsTheShownFrame() {
            using var resources = new PluginViewResources();
            Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary {
                Source = new Uri("/NINA.WPF.Base;component/Resources/Styles/ToggleButton.xaml", UriKind.Relative)
            });
            var context = new CrosshairContext { Image = CreateFrame(300, 200, PixelFormats.Gray16, 1) };
            var view = new NINA.View.ImageControlView { DataContext = context };
            using var viewHost = new HwndSource(new HwndSourceParameters("crosshair", 600, 500) { WindowStyle = 0 }) { RootVisual = view };
            Pump();
            var imageView = ((System.Windows.Controls.Grid)view.Content).Children.OfType<ImageView>().Single();
            var crosshair = ((System.Windows.Controls.StackPanel)imageView.ImageAreaContent).Children.OfType<System.Windows.Shapes.Path>().Single();
            var frame = (WpfImage)imageView.FindName("PART_Image");
            PumpUntil(() => frame.ActualWidth == 300 && crosshair.Width == 300);

            context.Image = CreateFrame(1500, 1000, PixelFormats.Gray16, 2);
            view.UpdateLayout();
            frame.ActualWidth.Should().Be(300, "the previous frame stays visible until the new copy exists");
            crosshair.Width.Should().Be(300);
            crosshair.Height.Should().Be(200);
            PumpUntil(() => frame.ActualWidth == 1500 && crosshair.Width == 1500);

            crosshair.Height.Should().Be(1000);
        }

        [Test]
        public void Image_ChangedWhileHidden_IsCopiedByAWorkerWhenTheViewIsShownAgain() {
            sut.Visibility = Visibility.Collapsed;
            Pump();
            var frame = new RecordingBitmap();
            frame.Freeze();

            sut.Image = frame;
            PumpFor(TimeSpan.FromMilliseconds(100));
            frame.Readers.Should().BeEmpty("a hidden view must neither create a copy nor let WPF convert the frame");
            shown.Source.Should().BeOfType<DrawingImage>();
            shown.Source.Width.Should().Be(frame.Width);
            shown.Source.Height.Should().Be(frame.Height);
            sut.Visibility = Visibility.Visible;
            PumpUntil(() => shown.Source is BitmapSource);

            shown.Source.Should().BeSameAs(DisplayBitmap.Get(frame));
            shown.Source.Should().NotBeSameAs(frame);
            frame.Readers.Should().NotBeEmpty().And.NotContain(Environment.CurrentManagedThreadId, "reading a full frame blocks the dispatcher");
        }

        [Test]
        public void DisplayBitmap_CopyIsExpected_AsLongAsAViewIsVisible() {
            BitmapSource frame = CreateFrame(300, 200, PixelFormats.Gray16, 1);

            DisplayBitmap.IsCopyExpected(frame).Should().BeTrue();
            sut.Visibility = Visibility.Collapsed;
            DisplayBitmap.IsCopyExpected(frame).Should().BeFalse();
            sut.Visibility = Visibility.Visible;
            DisplayBitmap.IsCopyExpected(frame).Should().BeTrue();
            host.RootVisual = null;
            DisplayBitmap.IsCopyExpected(frame).Should().BeFalse("the view was removed");
        }

        [Test]
        public void DisplayBitmap_CopyIsNoLongerExpected_AfterTheWindowOfAVisibleViewWasClosed() {
            BitmapSource frame = CreateFrame(300, 200, PixelFormats.Gray16, 1);
            sut.Visibility = Visibility.Collapsed;
            var view = new ImageView { Image = frame };
            var window = new Window {
                Content = view,
                Left = -10000,
                Width = 600,
                Height = 500,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                WindowStyle = WindowStyle.None
            };

            window.Show();
            Pump();
            view.IsVisible.Should().BeTrue();
            DisplayBitmap.IsCopyExpected(CreateFrame(30, 20, PixelFormats.Gray16, 2)).Should().BeTrue();
            window.Close();

            DisplayBitmap.IsCopyExpected(CreateFrame(30, 20, PixelFormats.Gray16, 2)).Should().BeFalse("no view is visible");
        }

        [Test]
        public void Image_ChangedWhileHidden_KeepsZoomAndScrollPosition() {
            sut.Image = CreateFrame(1500, 1000, PixelFormats.Gray16, 1);
            PumpUntil(() => shown.Source != null);
            var scale = (ScaleTransform)sut.FindName("PART_ScaleTransform");
            var scroll = (System.Windows.Controls.ScrollViewer)sut.PART_ScrollViewerBinding;
            scale.ScaleX = scale.ScaleY = 1;
            Pump();
            scroll.ScrollToHorizontalOffset(200);
            scroll.ScrollToVerticalOffset(100);
            Pump();
            sut.Visibility = Visibility.Collapsed;
            Pump();
            sut.Image = CreateFrame(1500, 1000, PixelFormats.Gray16, 2);

            sut.Visibility = Visibility.Visible;
            sut.UpdateLayout();
            shown.Source.Should().BeOfType<DrawingImage>();
            scroll.HorizontalOffset.Should().Be(200);
            PumpUntil(() => shown.Source is BitmapSource);
            Pump();

            scale.ScaleX.Should().Be(1);
            scroll.HorizontalOffset.Should().Be(200);
            scroll.VerticalOffset.Should().Be(100);
        }

        [Test]
        public void Image_ViewIsSwitchedWhileFramesArrive_EndsWithTheLastFrame() {
            // The width identifies the frame.
            for (int index = 0; index < 20; index++) {
                sut.Visibility = index % 3 == 0 ? Visibility.Collapsed : Visibility.Visible;
                sut.Image = CreateFrame(1000 + index, 700, PixelFormats.Gray16, index);
                if (index % 2 == 0) {
                    Pump();
                }
            }

            sut.Visibility = Visibility.Visible;
            PumpUntil(() => (shown.Source as BitmapSource)?.PixelWidth == 1019);
            PumpFor(TimeSpan.FromMilliseconds(200));

            shown.Source.Should().BeSameAs(DisplayBitmap.Get(sut.Image));
        }

        [Test]
        public void Image_ReplacedFrame_CanBeCollected([Values(false, true)] bool color) {
            (WeakReference frame, WeakReference copy) = ShowTemporaryFrame(color);
            Collect(() => frame.IsAlive);
            frame.IsAlive.Should().BeTrue("the view still shows this frame");

            sut.Image = CreateFrame(300, 200, PixelFormats.Bgra32, 2);
            Pump();
            Collect(() => frame.IsAlive || copy.IsAlive);

            frame.IsAlive.Should().BeFalse();
            copy.IsAlive.Should().BeFalse();
        }

        [Test]
        public void Image_NewFrameIsShown_OneCollectionReclaimsTheReplacedOne([Values(false, true)] bool color, [Values(false, true)] bool hidden) {
            sut.Visibility = hidden ? Visibility.Collapsed : Visibility.Visible;
            Pump();
            (WeakReference frame, WeakReference copy) = ShowTemporaryFrame(color);
            BitmapSource newFrame = CreateFrame(300, 200, color ? PixelFormats.Rgb48 : PixelFormats.Gray16, 2);

            sut.Image = newFrame;
            PumpUntil(() => DisplayBitmap.WhenShown(newFrame).IsCompleted);
            GC.Collect();

            frame.IsAlive.Should().BeFalse();
            copy.IsAlive.Should().BeFalse();
        }

        [Test]
        public void Image_HiddenViewGetsItFirst_IsReportedOnceTheVisibleViewShowsIt() {
            BitmapSource frame = CreateFrame(300, 200, PixelFormats.Gray16, 1);
            var hiddenView = new ImageView { Visibility = Visibility.Collapsed };

            hiddenView.Image = frame;
            Pump();

            DisplayBitmap.WhenShown(frame).IsCompleted.Should().BeFalse("the visible view still shows the image before");
            sut.Image = frame;
            PumpUntil(() => DisplayBitmap.WhenShown(frame).IsCompleted);
            shown.Source.Should().BeSameAs(DisplayBitmap.Get(frame));
        }

        [Test]
        public void DisplayBitmap_Copy_DoesNotKeepItsFrameAlive([Values(false, true)] bool color) {
            (WeakReference frame, BitmapSource copy) = CopyTemporaryFrame(color);

            Collect(() => frame.IsAlive);

            frame.IsAlive.Should().BeFalse("the shown copy must not hold the full 16 bit frame as well");
            copy.PixelWidth.Should().Be(300);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private (WeakReference Frame, WeakReference Copy) ShowTemporaryFrame(bool color) {
            sut.Image = CreateFrame(300, 200, color ? PixelFormats.Rgb48 : PixelFormats.Gray16, 1);
            PumpUntil(() => shown.Source != null);
            return (new WeakReference(sut.Image), new WeakReference(shown.Source));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (WeakReference Frame, BitmapSource Copy) CopyTemporaryFrame(bool color) {
            BitmapSource frame = CreateFrame(300, 200, color ? PixelFormats.Rgb48 : PixelFormats.Gray16, 1);
            return (new WeakReference(frame), DisplayBitmap.Get(frame));
        }

        /// <summary>
        /// A gray image that remembers the threads that read its pixels.
        /// </summary>
        private sealed class RecordingBitmap : DisplayBitmapTest.FailingBitmap {

            public RecordingBitmap() : base(failures: 0) {
            }

            public ConcurrentBag<int> Readers { get; } = [];

            public override void CopyPixels(Int32Rect sourceRect, Array target, int stride, int offset) {
                Readers.Add(Environment.CurrentManagedThreadId);
                base.CopyPixels(sourceRect, target, stride, offset);
            }
        }

        private sealed partial class CrosshairContext : ObservableObject {

            [ObservableProperty]
            private BitmapSource? image;

            public bool ShowCrossHair { get; set; } = true;
        }

        private static void Collect(Func<bool> isAlive) {
            for (int i = 0; i < 3 && isAlive(); i++) {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Pump();
            }
        }

        private static BitmapSource CreateFrame(int width, int height, PixelFormat format, int seed) {
            int stride = (width * format.BitsPerPixel + 7) / 8;
            var pixels = new byte[stride * height];
            new Random(seed).NextBytes(pixels);
            BitmapSource frame = BitmapSource.Create(width, height, 96, 96, format, null, pixels, stride);
            frame.Freeze();
            return frame;
        }

        private static byte[] Bgr32Pixels(BitmapSource image) {
            int stride = image.PixelWidth * 4;
            var pixels = new byte[stride * image.PixelHeight];
            new FormatConvertedBitmap(image, PixelFormats.Bgr32, null, 0).CopyPixels(pixels, stride, 0);
            return pixels;
        }

        private static void Pump() {
            DispatcherFrame frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }

        private static void PumpFor(TimeSpan duration) {
            Stopwatch elapsed = Stopwatch.StartNew();
            PumpUntil(() => elapsed.Elapsed > duration);
        }

        private static void PumpUntil(Func<bool> completed) {
            Stopwatch timeout = Stopwatch.StartNew();
            while (!completed()) {
                if (timeout.Elapsed > TimeSpan.FromSeconds(10)) {
                    throw new TimeoutException("The image was not shown.");
                }

                Pump();
            }
        }
    }
}
