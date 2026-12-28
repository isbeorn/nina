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
using NINA.Core.Enum;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NUnit.Framework;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DrawingPixelFormat = System.Drawing.Imaging.PixelFormat;

namespace NINA.Test.Image.ImageData {

    /// <summary>
    /// A debayered image stores no debayered pixels. The stretch debayers the image itself, the unstretched bitmap and the
    /// separate channels are created on request. All have to be the same as if every step had created its own bitmap.
    /// </summary>
    [TestFixture]
    public class DebayeredImagePixelTest {
        private const double Factor = 0.2;
        private const double BlackClipping = -2.8;

        // Wide enough that the 33 rows of the test images are processed in three strips
        private const int SeveralStrips = 4097;

        [Test]
        public async Task Stretch_MatchesSeparateSteps(
            [Values(SensorType.RGGB, SensorType.GBRG)] SensorType pattern,
            [Values(4, 35, 130, SeveralStrips)] int width,
            [Values(true, false)] bool unlinked) {
            var imageData = CreateImageData(width, 33);
            var expected = DebayerDirectly(imageData, pattern);
            var expectedStretch = await StretchDirectly(imageData, expected, unlinked);
            var debayered = imageData.RenderImage().Debayer(saveColorChannels: true, saveLumChannel: true, bayerPattern: pattern);

            var first = await debayered.Stretch(Factor, BlackClipping, unlinked);
            var second = await debayered.Stretch(Factor, BlackClipping, unlinked);

            AssertEqual(first.Image, expectedStretch);
            AssertEqual(second.Image, expectedStretch);
            first.OriginalImage.Should().BeSameAs(first.Image);
            AssertEqual(debayered.OriginalImage, expected.ImageSource);
            debayered.DebayeredData.Red.Should().Equal(expected.Data.Red);
            debayered.DebayeredData.Green.Should().Equal(expected.Data.Green);
            debayered.DebayeredData.Blue.Should().Equal(expected.Data.Blue);
            debayered.DebayeredData.Lum.Should().Equal(expected.Data.Lum);
        }

        [Test]
        public async Task OriginalImage_KeepsPixelsFromDebayering([Values(true, false)] bool stretchFirst) {
            var imageData = CreateImageData(64, 48);
            var expected = DebayerDirectly(imageData, SensorType.RGGB).ImageSource;
            var debayered = imageData.RenderImage().Debayer(saveColorChannels: true, saveLumChannel: false, bayerPattern: SensorType.RGGB);
            if (stretchFirst) {
                await debayered.Stretch(Factor, BlackClipping, unlinked: true);
            }

            Array.Clear(imageData.Data.FlatArray);
            Array.Clear(debayered.DebayeredData.Red);
            var images = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => debayered.OriginalImage)));

            images.Should().OnlyContain(image => ReferenceEquals(image, images[0]));
            debayered.Image.Should().BeSameAs(images[0]);
            AssertEqual(images[0], expected);
        }

        [Test]
        public void OriginalImage_DoesNotDependOnSourceThatCanChange() {
            var imageData = CreateImageData(64, 48);
            var source = new WriteableBitmap(imageData.RenderBitmapSource());
            var expected = DebayerDirectly(imageData, SensorType.RGGB).ImageSource;
            var debayered = new RenderedImage(source, imageData, null, null, null).Debayer(bayerPattern: SensorType.RGGB);

            // The stretch uses up the debayered pixels. The source belongs to this thread, so do not await.
            debayered.Stretch(Factor, BlackClipping, unlinked: false).Wait();
            source.WritePixels(new Int32Rect(0, 0, 64, 48), new ushort[64 * 48], 64 * sizeof(ushort), 0);

            AssertEqual(debayered.OriginalImage, expected);
        }

        /// <summary>
        /// The channels do not exist before somebody reads them. Until then the stretch counts their values while debayering.
        /// </summary>
        [Test]
        public async Task StretchUnlinked_ColorChannelsNotRead_MatchesSeparateSteps(
            [Values] bool saveLumChannel,
            [Values(SensorType.RGGB, SensorType.BGGR, SensorType.RGBG)] SensorType pattern,
            [Values(2, 35, 130, SeveralStrips)] int width) {
            var imageData = CreateImageData(width, 33);
            var expected = DebayerDirectly(imageData, pattern);
            var debayered = imageData.RenderImage().Debayer(saveColorChannels: true, saveLumChannel: saveLumChannel, bayerPattern: pattern);

            var stretched = (IDebayeredImage)await debayered.Stretch(Factor, BlackClipping, unlinked: true);

            AssertEqual(stretched.Image, await StretchDirectly(imageData, expected, unlinked: true));
            stretched.DebayeredData.Lum.Should().Equal(saveLumChannel ? expected.Data.Lum : []);
            stretched.DebayeredData.Red.Should().Equal(expected.Data.Red);
            stretched.DebayeredData.Green.Should().Equal(expected.Data.Green);
            stretched.DebayeredData.Blue.Should().Equal(expected.Data.Blue);
            stretched.DebayeredData.Red.Should().BeSameAs(debayered.DebayeredData.Red);
        }

        /// <summary>
        /// This happens when the unlinked stretch is switched on after the image was debayered, and the image is processed again.
        /// </summary>
        [Test]
        public async Task StretchUnlinked_ColorChannelsNotSaved_MatchesSeparateSteps() {
            var imageData = CreateImageData(130, 33);
            var expected = DebayerDirectly(imageData, SensorType.RGGB);
            var debayered = imageData.RenderImage().Debayer(saveColorChannels: false, saveLumChannel: true, bayerPattern: SensorType.RGGB);

            var stretched = (IDebayeredImage)await debayered.ReRender().Stretch(Factor, BlackClipping, unlinked: true);

            AssertEqual(stretched.Image, await StretchDirectly(imageData, expected, unlinked: true));
            stretched.DebayeredData.Red.Should().BeEmpty();
            stretched.DebayeredData.Lum.Should().Equal(expected.Data.Lum);
        }

        [Test]
        public async Task StretchUnlinked_ChangedColorChannels_UsesTheirStatistics([Values] bool replaceArray) {
            var imageData = CreateImageData(64, 48);
            var expected = DebayerDirectly(imageData, SensorType.RGGB);
            expected.Data.Red = expected.Data.Red.Select(x => (ushort)(x / 2)).ToArray();
            var debayered = imageData.RenderImage().Debayer(saveColorChannels: true, saveLumChannel: true, bayerPattern: SensorType.RGGB);

            if (replaceArray) {
                debayered.DebayeredData.Red = expected.Data.Red;
            } else {
                expected.Data.Red.CopyTo(debayered.DebayeredData.Red, 0);
            }
            var stretched = await debayered.Stretch(Factor, BlackClipping, unlinked: true);

            AssertEqual(stretched.Image, await StretchDirectly(imageData, expected, unlinked: true));
        }

        /// <summary>
        /// The stretch creates the luminance on the way. An array that a plugin reads or sets while it runs is the one that counts.
        /// </summary>
        [Test]
        public void SetLumIfMissing_LumReadOrReplaced_KeepsThatArray([Values] bool replaceArray) {
            var sut = new LRGBArrays(createLum: () => [1], createColors: null);
            ushort[] expected = [2];
            if (replaceArray) {
                sut.Lum = expected;
            } else {
                expected = sut.Lum;
            }

            sut.SetLumIfMissing([3]);

            sut.Lum.Should().BeSameAs(expected);
        }

        [Test]
        public async Task ReleaseLum_OnlyUsedInternally_IsCreatedAgainWithSameValues() {
            var imageData = CreateImageData(64, 48);
            var debayered = imageData.RenderImage().Debayer(saveColorChannels: true, saveLumChannel: true, bayerPattern: SensorType.RGGB);
            var stretched = await debayered.Stretch(Factor, BlackClipping, unlinked: true);
            var data = ((IDebayeredImage)stretched).DebayeredData;
            ushort[] first = data.ReadOnlyLum;

            data.ReleaseLum();

            data.IsLumCreated.Should().BeFalse();
            data.Lum.Should().NotBeSameAs(first).And.Equal(first);
        }

        [Test]
        public void ReleaseLum_ReadOrReplacedOutside_KeepsThatArray([Values] bool replaceArray) {
            var sut = new LRGBArrays(createLum: () => [1], createColors: null);
            ushort[] expected = [2];
            if (replaceArray) {
                sut.Lum = expected;
            } else {
                expected = sut.Lum;
            }

            sut.ReleaseLum();

            sut.Lum.Should().BeSameAs(expected);
        }

        [Test]
        public void ReleaseLum_WithoutFactory_KeepsArray() {
            ushort[] expected = [1];
            var sut = new LRGBArrays(expected, [], [], []);

            sut.ReleaseLum();

            sut.ReadOnlyLum.Should().BeSameAs(expected);
        }

        [Test]
        public async Task DebayeredData_KeepsPixelsFromDebayering([Values] bool stretchFirst) {
            var imageData = CreateImageData(64, 48);
            var expected = DebayerDirectly(imageData, SensorType.RGGB).Data;
            var debayered = imageData.RenderImage().Debayer(saveColorChannels: true, saveLumChannel: true, bayerPattern: SensorType.RGGB);

            Array.Clear(imageData.Data.FlatArray);
            if (stretchFirst) {
                await debayered.Stretch(Factor, BlackClipping, unlinked: true);
            }
            var arrays = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => debayered.DebayeredData.Green)));

            arrays.Should().OnlyContain(array => ReferenceEquals(array, arrays[0]));
            arrays[0].Should().Equal(expected.Green);
            debayered.DebayeredData.Lum.Should().Equal(expected.Lum);
        }

        [Test]
        public void DebayeredData_ChannelsNotRequested_AreEmptyOrMissing() {
            var rendered = CreateImageData(64, 48).RenderImage();

            rendered.Debayer().DebayeredData.Should().BeNull();
            rendered.Debayer(saveColorChannels: true).DebayeredData.Lum.Should().BeEmpty();
            rendered.Debayer(saveLumChannel: true).DebayeredData.Red.Should().BeEmpty();
            rendered.Debayer(saveLumChannel: true).DebayeredData.Lum.Should().HaveCount(64 * 48);
        }

        [Test]
        public void Debayer_UnsupportedPattern_FailsAtOnce() {
            var rendered = CreateImageData(64, 48).RenderImage();

            Action debayer = () => rendered.Debayer(bayerPattern: SensorType.Monochrome);

            debayer.Should().Throw<Accord.Imaging.InvalidImagePropertiesException>();
        }

        private static BaseImageData CreateImageData(int width, int height) {
            var random = new Random(width);
            var pixels = Enumerable.Range(0, width * height).Select(_ => (ushort)(random.Next(20) == 0 ? random.Next(ushort.MaxValue + 1) : random.Next(1000, 1400))).ToArray();
            return new ImageDataFactoryTestUtility().ImageDataFactory.CreateBaseImageData(pixels, width, height, 16, true, new ImageMetaData());
        }

        private static DebayeredImageData DebayerDirectly(IImageData imageData, SensorType pattern) {
            return ImageUtility.Debayer(imageData.RenderBitmapSource(), DrawingPixelFormat.Format16bppGrayScale, true, true, pattern);
        }

        private static async Task<BitmapSource> StretchDirectly(IImageData imageData, DebayeredImageData debayered, bool unlinked) {
            using var bitmap = ImageUtility.BitmapFromSource(debayered.ImageSource, DrawingPixelFormat.Format48bppRgb);
            if (!unlinked) {
                return ImageUtility.Stretch(await imageData.Statistics.Task, bitmap, PixelFormats.Rgb48, Factor, BlackClipping);
            }

            return ImageUtility.StretchUnlinked(
                ImageStatistics.Create(imageData.Properties, debayered.Data.Red),
                ImageStatistics.Create(imageData.Properties, debayered.Data.Green),
                ImageStatistics.Create(imageData.Properties, debayered.Data.Blue),
                bitmap,
                PixelFormats.Rgb48,
                Factor,
                BlackClipping);
        }

        private static void AssertEqual(BitmapSource actual, BitmapSource expected) {
            actual.Format.Should().Be(expected.Format);
            actual.GetType().Should().Be(expected.GetType());
            actual.IsFrozen.Should().BeTrue();
            actual.Palette.Should().BeSameAs(expected.Palette);
            (actual.PixelWidth, actual.PixelHeight, actual.DpiX, actual.DpiY).Should().Be((expected.PixelWidth, expected.PixelHeight, expected.DpiX, expected.DpiY));
            ReadPixels(actual).AsSpan().SequenceEqual(ReadPixels(expected)).Should().BeTrue("all pixels have to be equal");
        }

        private static ushort[] ReadPixels(BitmapSource source) {
            var rowLength = source.PixelWidth * 3;
            var pixels = new ushort[rowLength * source.PixelHeight];
            source.CopyPixels(pixels, rowLength * sizeof(ushort), 0);
            return pixels;
        }
    }
}
