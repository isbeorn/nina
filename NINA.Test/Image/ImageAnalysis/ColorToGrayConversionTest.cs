#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using Accord.Imaging.Filters;
using FluentAssertions;
using Moq;
using NINA.Core.Enum;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DrawingPixelFormat = System.Drawing.Imaging.PixelFormat;
using PixelFormat = System.Windows.Media.PixelFormat;

namespace NINA.Test.Image.ImageAnalysis {

    [TestFixture]
    public class ColorToGrayConversionTest {
        private const byte RedAsGray = (int)(0.2125 * ushort.MaxValue) >> 8;
        private const byte GreenAsGray = (int)(0.7154 * ushort.MaxValue) >> 8;
        private const byte BlueAsGray = (int)(0.0721 * ushort.MaxValue) >> 8;

        [TestCase(ushort.MaxValue, 0, 0, RedAsGray)]
        [TestCase(0, ushort.MaxValue, 0, GreenAsGray)]
        [TestCase(0, 0, ushort.MaxValue, BlueAsGray)]
        public async Task StarAnnotator_WeightsColorChannelsByLuminance(int red, int green, int blue, byte expected) {
            BitmapSource source = CreateRgb48(16, 9, (_, _) => ((ushort)red, (ushort)green, (ushort)blue));

            BitmapSource annotated = await new StarAnnotator().GetAnnotatedImage(new StarDetectionParams(), new StarDetectionResult(), source);

            ReadPixels(annotated).Should().OnlyContain(x => x == expected);
        }

        [TestCase(ushort.MaxValue, 0, 0, RedAsGray)]
        [TestCase(0, ushort.MaxValue, 0, GreenAsGray)]
        [TestCase(0, 0, ushort.MaxValue, BlueAsGray)]
        public void BahtinovAnalysis_WeightsColorChannelsByLuminance(int red, int green, int blue, byte expected) {
            BitmapSource source = CreateRgb48(32, 32, (_, _) => ((ushort)red, (ushort)green, (ushort)blue));

            BahtinovImage result = new BahtinovAnalysis(source, Colors.White).GrabBahtinov();

            ReadPixels(result.Image).Should().OnlyContain(x => x == expected);
        }

        /// <summary>
        /// The stars are so faint that they only survive the conversion to 8 bit gray with the red weight of 0.2125, but not with the blue weight of 0.0721.
        /// </summary>
        [TestCase(true, 4)]
        [TestCase(false, 0)]
        public async Task StarDetection_WeightsColorChannelsByLuminance(bool redStars, int expectedStars) {
            const int size = 200;
            ushort[] stars = CreateStarField(size, amplitude: 3500);
            BitmapSource source = CreateRgb48(size, size, (x, y) => redStars ? (stars[y * size + x], (ushort)0, (ushort)0) : ((ushort)0, (ushort)0, stars[y * size + x]));
            IRenderedImage image = CreateRenderedImage(source, stars);

            StarDetectionResult result = await new StarDetection().Detect(
                image,
                PixelFormats.Rgb48,
                new StarDetectionParams() { Sensitivity = StarSensitivityEnum.Normal, NoiseReduction = NoiseReductionEnum.None },
                progress: null,
                CancellationToken.None);

            result.StarList.Count.Should().Be(expectedStars);
        }

        [Test]
        public void BahtinovAnalysis_AcceptsAnnotatedImage() {
            var pixels = new byte[32 * 32 * 3];
            Array.Fill(pixels, (byte)100);
            BitmapSource source = CreateSource(pixels, 32, 32, PixelFormats.Bgr24);

            BahtinovImage result = new BahtinovAnalysis(source, Colors.White).GrabBahtinov();

            ReadPixels(result.Image).Should().OnlyContain(x => x == 100);
        }

        [TestCase(1.0)]
        [TestCase(0.55)]
        public async Task ContrastDetection_MeasuresColorImageLikeItsLuminance(double innerCropRatio) {
            const int size = 200;
            ushort[] stars = CreateStarField(size, amplitude: 60000);
            BitmapSource color = CreateRgb48(size, size, (x, y) => (stars[y * size + x], (ushort)(stars[y * size + x] / 2), (ushort)(stars[y * size + x] / 3)));
            ushort[] luminance = stars.Select(x => (ushort)(0.0721 * (x / 3) + 0.7154 * (x / 2) + 0.2125 * x)).ToArray();
            var parameters = new ContrastDetectionParams() {
                Method = ContrastDetectionMethodEnum.Sobel,
                NoiseReduction = NoiseReductionEnum.None,
                UseROI = innerCropRatio < 1,
                InnerCropRatio = innerCropRatio
            };

            ContrastDetectionResult expected = await new ContrastDetection().Measure(CreateRenderedImage(CreateSource(luminance, size, size, PixelFormats.Gray16), stars), parameters, null, CancellationToken.None);
            ContrastDetectionResult actual = await new ContrastDetection().Measure(CreateRenderedImage(color, stars), parameters, null, CancellationToken.None);

            expected.AverageContrast.Should().BeGreaterThan(0);
            actual.AverageContrast.Should().Be(expected.AverageContrast);
        }

        [Test]
        public void ToGray8_EqualsAccordConversion([Values(1, 2, 3, 8, 9, 10, 17, 35, 257)] int width, [Values(1, 2, 7)] int height, [Values] PixelPattern pattern) {
            BitmapSource source = CreateSource(CreatePixels(width * height * 3, pattern), width, height, PixelFormats.Rgb48);

            using Bitmap expected = ConvertWithAccord(source);
            using Bitmap actual = GrayConversion.ToGray8(source);

            AssertEqual(actual, expected);
        }

        [Test]
        public void ToGray8_ConvertsImagesOfSeveralStrips() {
            const int width = 1501;
            const int height = 200;
            BitmapSource source = CreateSource(CreatePixels(width * height * 3, PixelPattern.Random), width, height, PixelFormats.Rgb48);
            BitmapSource cropped = new CroppedBitmap(source, new Int32Rect(3, 5, 1201, 150));
            BitmapSource computed = new TransformedBitmap(source, new ScaleTransform(1, -1));

            foreach (BitmapSource image in new[] { source, cropped, computed }) {
                using Bitmap expected = ConvertWithAccord(image);
                using Bitmap actual = GrayConversion.ToGray8(image);

                AssertEqual(actual, expected);
            }
        }

        /// <summary>
        /// The vector path divides by multiplying with a rounded single precision factor, so every value that can reach the division is checked.
        /// </summary>
        [Test]
        public void ToGray8_DividesAllPossibleSumsCorrectly() {
            const int maxSum = ushort.MaxValue * 10000;
            const int columns = 400;
            const int width = columns + 8; // The last pixels of a row are converted without vectors
            const int height = 400;
            var pixels = new ushort[width * height * 3];
            var dividends = new List<int>();
            for (int i = 0; i < columns * height; i++) {
                // The division sees the sum without its lower 12 bits. The channel values lead to a sum right below the next step
                int target = (int)Math.Min((i + 1) * 4096L - 1, maxSum);
                int green = Math.Min(target / 7154, ushort.MaxValue);
                int red = Math.Min((target - 7154 * green) / 2125, ushort.MaxValue);
                int blue = (target - 7154 * green - 2125 * red) / 721;
                dividends.Add((2125 * red + 7154 * green + 721 * blue) >> 12);

                int position = (i / columns * width + i % columns) * 3;
                (pixels[position], pixels[position + 1], pixels[position + 2]) = ((ushort)red, (ushort)green, (ushort)blue);
            }
            BitmapSource source = CreateSource(pixels, width, height, PixelFormats.Rgb48);

            using Bitmap expected = ConvertWithAccord(source);
            using Bitmap actual = GrayConversion.ToGray8(source);

            dividends.Distinct().SequenceEqual(Enumerable.Range(0, (maxSum >> 12) + 1)).Should().BeTrue();
            AssertEqual(actual, expected);
        }

        private static IEnumerable<TestCaseData> FormatsWith8BitChannels() {
            yield return new TestCaseData(PixelFormats.Bgr24, new byte[] { 50, 100, 200 });
            yield return new TestCaseData(PixelFormats.Rgb24, new byte[] { 200, 100, 50 });
            yield return new TestCaseData(PixelFormats.Bgr32, new byte[] { 50, 100, 200, 0 });
            yield return new TestCaseData(PixelFormats.Bgra32, new byte[] { 50, 100, 200, 255 });
            yield return new TestCaseData(PixelFormats.Pbgra32, new byte[] { 50, 100, 200, 255 });
        }

        [TestCaseSource(nameof(FormatsWith8BitChannels))]
        public void ToGray8_ConvertsOtherFormatsToLuminance(PixelFormat format, byte[] pixel) {
            BitmapSource source = CreateSource(Enumerable.Repeat(pixel, 20 * 3).SelectMany(x => x).ToArray(), 20, 3, format);

            using Bitmap actual = GrayConversion.ToGray8(source);

            ReadPixels(actual).Should().HaveCount(20 * 3).And.OnlyContain(x => x == 118);
        }

        [Test]
        public void ToGray8_ConvertsFloatingPointGray() {
            BitmapSource source = CreateSource(new[] { 0f, 0.25f, 0.5f, 1f }, 4, 1, PixelFormats.Gray32Float);

            using Bitmap actual = GrayConversion.ToGray8(source);

            byte[] pixels = ReadPixels(actual);
            pixels.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
            pixels[0].Should().Be(0);
            pixels[3].Should().Be(byte.MaxValue);
        }

        [Test]
        public async Task StarDetection_AcceptsImageWith8BitChannels() {
            const int size = 200;
            ushort[] stars = CreateStarField(size, amplitude: 60000);
            BitmapSource source = CreateSource(stars.SelectMany(x => Enumerable.Repeat((byte)(x >> 8), 3)).ToArray(), size, size, PixelFormats.Bgr24);

            StarDetectionResult result = await new StarDetection().Detect(
                CreateRenderedImage(source, stars),
                PixelFormats.Rgb48,
                new StarDetectionParams() { Sensitivity = StarSensitivityEnum.Normal, NoiseReduction = NoiseReductionEnum.None },
                progress: null,
                CancellationToken.None);

            result.StarList.Should().HaveCount(4);
        }

        /// <summary>
        /// Luminances that are exact multiples of 256 can end up in the lower gray value, because the floating point sum is rounded.
        /// </summary>
        [Test]
        public void ToGray8_KeepsRoundingOnGrayValueBoundaries() {
            const int divisor = 256 * 10000;
            const int inverseOfBlueWeight = 1029681; // 721 * 1029681 = 1 modulo divisor
            var random = new Random(3);
            var pixels = new List<ushort>();
            while (pixels.Count < 3 * 4096) {
                int red = random.Next(ushort.MaxValue + 1);
                int green = random.Next(ushort.MaxValue + 1);
                long blue = (long)(divisor - (2125 * red + 7154 * green) % divisor) * inverseOfBlueWeight % divisor;
                if (blue <= ushort.MaxValue) {
                    pixels.AddRange(new[] { (ushort)red, (ushort)green, (ushort)blue });
                }
            }
            BitmapSource source = CreateSource(pixels.ToArray(), 64, 64, PixelFormats.Rgb48);

            using Bitmap expected = ConvertWithAccord(source);
            using Bitmap actual = GrayConversion.ToGray8(source);

            byte[] exact = pixels.Chunk(3).Select(x => (byte)((2125 * x[0] + 7154 * x[1] + 721 * x[2]) / divisor)).ToArray();
            ReadPixels(expected).Should().NotEqual(exact);
            AssertEqual(actual, expected);
        }

        [Test]
        public void ToGray24_EqualsDrawnGray8([Values(1, 2, 3, 8, 15, 16, 17, 35, 257)] int width, [Values(1, 2, 7)] int height, [Values] PixelPattern pattern, [Values] bool isColor) {
            AssertGray24EqualsDrawnGray8(width, height, pattern, isColor);
        }

        [Test]
        public void ToGray24_ConvertsImagesOfSeveralStrips([Values] bool isColor) {
            AssertGray24EqualsDrawnGray8(width: 1501, height: 200, PixelPattern.Random, isColor);
        }

        private static void AssertGray24EqualsDrawnGray8(int width, int height, PixelPattern pattern, bool isColor) {
            PixelFormat format = isColor ? PixelFormats.Rgb48 : PixelFormats.Gray16;
            BitmapSource source = CreateSource(CreatePixels(width * height * format.BitsPerPixel / 16, pattern), width, height, format);

            using Bitmap gray = isColor ? ConvertWithAccord(source) : ImageUtility.Convert16BppTo8Bpp(source);
            using var expected = new Bitmap(width, height, DrawingPixelFormat.Format24bppRgb);
            using (Graphics graphics = Graphics.FromImage(expected)) {
                graphics.DrawImage(gray, 0, 0);
            }
            using Bitmap actual = GrayConversion.ToGray24(source);

            AssertEqual(actual, expected);
        }

        [Test]
        public async Task ContrastDetection_CropsLikeAccord() {
            const int width = 201;
            const int height = 163;
            const double cropRatio = 0.55;
            BitmapSource source = CreateSource(CreatePixels(width * height, PixelPattern.Random), width, height, PixelFormats.Gray16);
            using Bitmap gray = ImageUtility.Convert16BppTo8Bpp(source);
            using Bitmap cropped = new Crop(DetectionUtility.GetCropRectangle(gray, cropRatio)).Apply(gray);
            ushort[] croppedPixels = ReadPixels(cropped).Select(x => (ushort)(x << 8)).ToArray();
            var parameters = new ContrastDetectionParams() { Method = ContrastDetectionMethodEnum.Laplace };

            ContrastDetectionResult expected = await new ContrastDetection().Measure(CreateRenderedImage(CreateSource(croppedPixels, cropped.Width, cropped.Height, PixelFormats.Gray16), croppedPixels), parameters, null, CancellationToken.None);
            parameters.UseROI = true;
            parameters.InnerCropRatio = cropRatio;
            ContrastDetectionResult actual = await new ContrastDetection().Measure(CreateRenderedImage(source, croppedPixels), parameters, null, CancellationToken.None);

            expected.AverageContrast.Should().BeGreaterThan(0);
            actual.AverageContrast.Should().Be(expected.AverageContrast);
        }

        /// <summary>
        /// Gray8 sources are converted before they are resized. Gray16 sources with the same upper bytes have to give the same contrast.
        /// </summary>
        [Test]
        public async Task ContrastDetection_LargeImage_MatchesReductionOfFullSizeConversion(
            [Values(ContrastDetectionMethodEnum.Sobel, ContrastDetectionMethodEnum.Laplace)] ContrastDetectionMethodEnum method,
            [Values] NoiseReductionEnum noiseReduction,
            [Values(1.0, 0.8)] double innerCropRatio) {
            const int width = 2003;
            const int height = 141;
            ushort[] pixels = CreatePixels(width * height, PixelPattern.Random);
            var parameters = new ContrastDetectionParams() {
                Method = method,
                NoiseReduction = noiseReduction,
                UseROI = innerCropRatio < 1,
                InnerCropRatio = innerCropRatio
            };

            BitmapSource gray8 = CreateSource(pixels.Select(x => (byte)(x >> 8)).ToArray(), width, height, PixelFormats.Gray8);
            BitmapSource gray16 = CreateSource(pixels, width, height, PixelFormats.Gray16);
            ContrastDetectionResult expected = await new ContrastDetection().Measure(CreateRenderedImage(gray8, pixels), parameters, null, CancellationToken.None);
            ContrastDetectionResult actual = await new ContrastDetection().Measure(CreateRenderedImage(gray16, pixels), parameters, null, CancellationToken.None);

            expected.AverageContrast.Should().BeGreaterThan(0);
            actual.AverageContrast.Should().Be(expected.AverageContrast);
        }

        public enum PixelPattern { Black, White, Random, NearWhite, MultiplesOf256, Ramp }

        private static ushort[] CreatePixels(int count, PixelPattern pattern) {
            var random = new Random(count);
            return Enumerable.Range(0, count).Select(i => (ushort)(pattern switch {
                PixelPattern.Black => 0,
                PixelPattern.White => ushort.MaxValue,
                PixelPattern.Random => random.Next(ushort.MaxValue + 1),
                PixelPattern.NearWhite => ushort.MaxValue - random.Next(4),
                PixelPattern.MultiplesOf256 => i / 3 * 256,
                _ => i * 97
            })).ToArray();
        }

        /// <summary>
        /// The chain of full frame copies that GrayConversion replaces.
        /// </summary>
        private static Bitmap ConvertWithAccord(BitmapSource source) {
            using Bitmap color = ImageUtility.BitmapFromSource(source, DrawingPixelFormat.Format48bppRgb);
            using Bitmap gray = new Grayscale(cr: 0.0721, cg: 0.7154, cb: 0.2125).Apply(color);
            return Accord.Imaging.Image.Convert16bppTo8bpp(gray);
        }

        private static void AssertEqual(Bitmap actual, Bitmap expected) {
            actual.Size.Should().Be(expected.Size);
            actual.PixelFormat.Should().Be(expected.PixelFormat);
            actual.HorizontalResolution.Should().Be(expected.HorizontalResolution);
            actual.VerticalResolution.Should().Be(expected.VerticalResolution);
            actual.Palette.Entries.Should().Equal(expected.Palette.Entries);
            ReadPixels(actual).AsSpan().SequenceEqual(ReadPixels(expected)).Should().BeTrue();
        }

        private static byte[] ReadPixels(Bitmap bitmap) {
            int rowBytes = bitmap.Width * System.Drawing.Image.GetPixelFormatSize(bitmap.PixelFormat) / 8;
            var pixels = new byte[rowBytes * bitmap.Height];
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, bitmap.PixelFormat);
            for (int y = 0; y < bitmap.Height; y++) {
                Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * rowBytes, rowBytes);
            }

            bitmap.UnlockBits(data);
            return pixels;
        }

        private static ushort[] CreateStarField(int size, double amplitude) {
            var pixels = new ushort[size * size];
            foreach (var (starX, starY) in new[] { (50, 50), (150, 50), (50, 150), (150, 150) }) {
                for (int y = -12; y <= 12; y++) {
                    for (int x = -12; x <= 12; x++) {
                        pixels[(starY + y) * size + starX + x] = (ushort)(amplitude * Math.Exp(-(x * x + y * y) / 32d));
                    }
                }
            }

            return pixels;
        }

        private static IRenderedImage CreateRenderedImage(BitmapSource source, ushort[] pixels) {
            var imageData = new Mock<IImageData>();
            imageData.SetupGet(x => x.Properties).Returns(new ImageProperties(source.PixelWidth, source.PixelHeight, bitDepth: 16, isBayered: false, gain: 0, offset: 0));
            imageData.SetupGet(x => x.Data).Returns(new ImageArray(pixels));
            imageData.SetupGet(x => x.MetaData).Returns(new ImageMetaData());

            var image = new Mock<IRenderedImage>();
            image.SetupGet(x => x.RawImageData).Returns(imageData.Object);
            image.SetupGet(x => x.Image).Returns(source);
            image.SetupGet(x => x.OriginalImage).Returns(source);
            return image.Object;
        }

        private static BitmapSource CreateRgb48(int width, int height, Func<int, int, (ushort Red, ushort Green, ushort Blue)> pixelFactory) {
            var pixels = new ushort[width * height * 3];
            for (int i = 0; i < width * height; i++) {
                (pixels[i * 3], pixels[i * 3 + 1], pixels[i * 3 + 2]) = pixelFactory(i % width, i / width);
            }

            return CreateSource(pixels, width, height, PixelFormats.Rgb48);
        }

        private static BitmapSource CreateSource(Array pixels, int width, int height, PixelFormat format) {
            var source = BitmapSource.Create(width, height, 96, 96, format, null, pixels, width * format.BitsPerPixel / 8);
            source.Freeze();
            return source;
        }

        private static byte[] ReadPixels(BitmapSource source) {
            int stride = source.PixelWidth * source.Format.BitsPerPixel / 8;
            var pixels = new byte[stride * source.PixelHeight];
            source.CopyPixels(pixels, stride, 0);
            return pixels;
        }
    }
}
