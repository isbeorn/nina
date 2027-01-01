#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using Accord.Imaging;
using Accord.Imaging.Filters;
using FluentAssertions;
using NINA.Image.ImageAnalysis;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;
using WpfPixelFormat = System.Windows.Media.PixelFormat;

namespace NINA.Test.Image.ImageAnalysis {

    /// <summary>
    /// The star detection kernels have to produce the same bytes as the filters they replaced.
    /// </summary>
    [TestFixture]
    public class StarDetectionKernelTest {
        private const byte LowThreshold = 10;
        private const byte HighThreshold = 80;

        private static readonly Size[] Sizes = {
            new(1, 1), new(2, 2), new(3, 3), new(4, 3), new(3, 7), new(4, 9), new(5, 5), new(6, 5), new(7, 9), new(11, 6), new(12, 12), new(13, 4),
            new(17, 33), new(65, 20), new(66, 21), new(67, 22), new(130, 41), new(203, 149)
        };

        /// <summary>
        /// Verifies blur and edge detection against the Accord filter, which also mixes unblurred border pixels into the hysteresis.
        /// </summary>
        [Test]
        public void DetectEdgesInPlace_WithBlurMatchesAccordCannyEdgeDetector() {
            foreach (var (name, size, pixels) in CreateImages(Sizes)) {
                using Bitmap expected = CreateBitmap(pixels, size);
                using Bitmap actual = CreateBitmap(pixels, size);

                new CannyEdgeDetector(LowThreshold, HighThreshold).ApplyInPlace(expected);
                CannyKernel.DetectEdgesInPlace(actual, applyBlur: true, LowThreshold, HighThreshold);

                AssertEqual(GetPixels(actual), GetPixels(expected), $"{name} {size}");
            }
        }

        /// <summary>
        /// Verifies threshold, dilation and structures against the filters that did this step by step, for edges and for any other image.
        /// </summary>
        [Test]
        public void FindStructures_MatchesAccordFilters() {
            Size[] sizes = Sizes.Where(size => Math.Min(size.Width, size.Height) >= 3).Concat([new(63, 9), new(64, 9), new(128, 30), new(129, 30), new(320, 100)]).ToArray();

            foreach (var (name, size, pixels) in CreateImages(sizes)) {
                foreach (bool isEdgeImage in new[] { false, true }) {
                    using Bitmap image = CreateBitmap(pixels, size);
                    if (isEdgeImage) {
                        CannyKernel.DetectEdgesInPlace(image, applyBlur: false, LowThreshold, HighThreshold);
                    }

                    using StructureMap actual = StructureKernel.FindStructures(image);
                    new SISThreshold().ApplyInPlace(image);
                    new BinaryDilation3x3().ApplyInPlace(image);

                    AssertSameStructures(actual, image, $"{name} {size} {(isEdgeImage ? "edges" : "image")}");
                }
            }
        }

        [Test]
        public void FindStructures_ImageWithoutInnerPixels_ThrowsLikeTheAccordFilter([Values(2, 3)] int width) {
            var size = new Size(width, 5 - width);
            using Bitmap image = CreateBitmap(new byte[size.Width * size.Height], size);

            Action accord = () => new BinaryDilation3x3().ApplyInPlace(image);
            Action kernel = () => StructureKernel.FindStructures(image).Dispose();

            accord.Should().Throw<InvalidImagePropertiesException>();
            kernel.Should().Throw<InvalidImagePropertiesException>();
        }

        /// <summary>
        /// Verifies structures of any shape. The ones above always come out of a dilation. Dense noise needs more memory than the map starts with.
        /// </summary>
        [Test]
        public void StructureMap_MatchesBlobCounter() {
            Size[] sizes = [new(2, 1), new(2, 9), new(3, 3), new(17, 1), new(16, 16), new(41, 33), new(63, 20), new(64, 20), new(65, 20), new(120, 90), new(128, 40), new(300, 200)];
            var random = new Random(1);

            foreach (Size size in sizes) {
                var images = new List<(string Name, Func<int, int, bool> IsWhite)> {
                    ("black", (_, _) => false),
                    ("white", (_, _) => true),
                    ("checkerboard", (x, y) => (x + y) % 2 == 0),
                    ("separate pixels", (x, y) => x % 2 == 0 && y % 2 == 0),
                    ("rows", (_, y) => y % 2 == 0),
                    ("columns", (x, _) => x % 2 == 0),
                    ("comb open at the top", (x, y) => x % 3 == 0 || y == size.Height - 1),
                    ("comb open at the bottom", (x, y) => x % 3 == 0 || y == 0),
                    ("falling lines", (x, y) => (x - y) % 7 == 0),
                    ("rising lines", (x, y) => (x + y) % 7 == 0),
                    ("zigzag", (x, y) => x % 16 == Math.Abs((y % 16) - 8)),
                    ("nested frames", (x, y) => Math.Min(Math.Min(x, y), Math.Min(size.Width - 1 - x, size.Height - 1 - y)) % 2 == 0)
                };
                images.AddRange(new[] { 1, 5, 10, 25, 35, 40, 50, 65, 90 }.Select(density => ($"{density}% noise", (Func<int, int, bool>)((_, _) => random.Next(100) < density))));

                foreach (var (name, isWhite) in images) {
                    byte[] pixels = Create(size, (x, y) => isWhite(x, y) ? byte.MaxValue : 0);
                    using Bitmap image = CreateBitmap(pixels, size);

                    var actual = new StructureMap(size.Width, size.Height);
                    for (int y = 0; y < size.Height; y++) {
                        var mask = new ulong[StructureMap.GetWordsPerRow(size.Width)];
                        for (int x = 0; x < size.Width; x++) {
                            mask[x / 64] |= pixels[(y * size.Width) + x] == 0 ? 0 : 1UL << (x % 64);
                        }

                        actual.AddRow(mask);
                    }

                    AssertSameStructures(actual, image, $"{name} {size}");
                    actual.Dispose();
                }
            }
        }

        /// <summary>
        /// Verifies the detector without blur for in-place use and for a new destination.
        /// </summary>
        [TestCase(10, 80)]
        [TestCase(20, 100)]
        [TestCase(80, 10)]
        [TestCase(0, 0)]
        [TestCase(0, 255)]
        [TestCase(255, 255)]
        public void NoBlurCannyEdgeDetector_MatchesPreviousImplementation(byte lowThreshold, byte highThreshold) {
            var detector = new NoBlurCannyEdgeDetector(lowThreshold, highThreshold);

            foreach (var (name, size, pixels) in CreateImages(Sizes)) {
                byte[] expectedInPlace = (byte[])pixels.Clone();
                byte[] expectedNew = new byte[pixels.Length];
                LegacyStarDetectionFilters.DetectEdges(pixels, expectedInPlace, size.Width, size.Height, lowThreshold, highThreshold);
                LegacyStarDetectionFilters.DetectEdges(pixels, expectedNew, size.Width, size.Height, lowThreshold, highThreshold);

                using Bitmap bitmap = CreateBitmap(pixels, size);
                using Bitmap kernelResult = CreateBitmap(pixels, size);
                using Bitmap result = detector.Apply(bitmap);
                detector.ApplyInPlace(bitmap);
                CannyKernel.DetectEdgesInPlace(kernelResult, applyBlur: false, lowThreshold, highThreshold);

                AssertEqual(GetPixels(result), expectedNew, $"{name} {size} new image");
                AssertEqual(GetPixels(bitmap), expectedInPlace, $"{name} {size} in place");
                AssertEqual(GetPixels(kernelResult), expectedInPlace, $"{name} {size} kernel");
            }
        }

        /// <summary>
        /// Verifies that a partial rectangle behaves like an image of its own and leaves the surrounding pixels alone.
        /// </summary>
        [Test]
        public void NoBlurCannyEdgeDetector_ProcessesOnlyTheRequestedRectangle() {
            var size = new Size(101, 47);
            var rectangle = new Rectangle(7, 5, 83, 31);

            foreach (var (name, _, pixels) in CreateImages(size)) {
                byte[] region = Copy(pixels, size, rectangle);
                LegacyStarDetectionFilters.DetectEdges((byte[])region.Clone(), region, rectangle.Width, rectangle.Height, LowThreshold, HighThreshold);

                using Bitmap bitmap = CreateBitmap(pixels, size);
                new NoBlurCannyEdgeDetector(LowThreshold, HighThreshold).ApplyInPlace(bitmap, rectangle);
                byte[] actual = GetPixels(bitmap);

                AssertEqual(Copy(actual, size, rectangle), region, name);
                var outside = Enumerable.Range(0, pixels.Length).Where(i => !rectangle.Contains(i % size.Width, i / size.Width));
                outside.Should().OnlyContain(i => actual[i] == pixels[i], name);
            }
        }

        /// <summary>
        /// Verifies rectangles without inner pixels. They only get a black border and nothing at all if they are empty, for
        /// example because a region merely touches the image. The memory around the image has to stay untouched.
        /// </summary>
        [Test]
        public void NoBlurCannyEdgeDetector_SmallOrEmptyRectangleClearsOnlyItsPixels() {
            var size = new Size(64, 40);
            const int rowsAround = 3;
            byte[] pixels = CreateNoise(new Size(size.Width, size.Height + (2 * rowsAround)), 1, 256);
            var rectangles =
                from width in new[] { 0, 1, 2, size.Width }
                from height in new[] { 0, 1, 2, size.Height }
                where width <= 2 || height <= 2
                from left in new[] { 0, size.Width - width }
                from top in new[] { 0, size.Height - height }
                select new Rectangle(left, top, width, height);

            foreach (Rectangle rectangle in rectangles) {
                byte[] memory = CreatePinnedCopy(pixels);
                byte[] expected = pixels.Select((value, i) => rectangle.Contains(i % size.Width, (i / size.Width) - rowsAround) ? (byte)0 : value).ToArray();

                new NoBlurCannyEdgeDetector(LowThreshold, HighThreshold).ApplyInPlace(WrapMemory(memory, rowsAround * size.Width, size), rectangle);

                AssertEqual(memory, expected, rectangle.ToString());
            }
        }

        /// <summary>
        /// Verifies images that share their memory. The whole source is read before the first pixel is written.
        /// </summary>
        [Test]
        public void NoBlurCannyEdgeDetector_SupportsOverlappingSourceAndDestination([Values(0, 5, -5, 192, -192)] int offset) {
            var size = new Size(64, 40);
            const int sourceStart = 256;
            byte[] memory = CreatePinnedCopy(CreateStars(new Size(size.Width, size.Height + 8), background: 30, noise: 6));
            byte[] expected = (byte[])memory.Clone();
            byte[] expectedImage = memory.AsSpan(sourceStart + offset, size.Width * size.Height).ToArray();
            LegacyStarDetectionFilters.DetectEdges(memory.AsSpan(sourceStart, expectedImage.Length).ToArray(), expectedImage, size.Width, size.Height, LowThreshold, HighThreshold);
            expectedImage.CopyTo(expected, sourceStart + offset);

            new NoBlurCannyEdgeDetector(LowThreshold, HighThreshold).Apply(WrapMemory(memory, sourceStart, size), WrapMemory(memory, sourceStart + offset, size));

            AssertEqual(memory, expected, $"offset {offset}");
        }

        /// <summary>
        /// Verifies the source image is still usable after Apply. It used to be disposed along with its memory.
        /// </summary>
        [Test]
        public void NoBlurCannyEdgeDetector_ApplyKeepsUnmanagedSource() {
            using UnmanagedImage source = UnmanagedImage.Create(16, 16, PixelFormat.Format8bppIndexed);

            using UnmanagedImage edges = new NoBlurCannyEdgeDetector(LowThreshold, HighThreshold).Apply(source);

            source.ImageData.Should().NotBe(IntPtr.Zero);
        }

        /// <summary>
        /// Verifies the blur for the radii of the noise reduction settings and for a few larger ones.
        /// </summary>
        [Test]
        public void FastGaussianBlur_MatchesPreviousImplementation([Values(0, 1, 2, 3, 4, 5, 7, 20)] int radial) {
            Size[] sizes = Sizes.Where(size => Math.Min(size.Width, size.Height) > 2 * (radial + 1)).ToArray();

            foreach (var (name, size, pixels) in CreateImages(sizes)) {
                using Bitmap bitmap = CreateBitmap(pixels, size);
                using Bitmap actual = new FastGaussianBlur(bitmap).Process(radial);

                AssertEqual(GetPixels(actual), LegacyStarDetectionFilters.BoxBlurThreeTimes(pixels, size.Width, size.Height, radial), $"{name} {size}");
                AssertEqual(GetPixels(bitmap), pixels, $"{name} {size} source");
            }
        }

        /// <summary>
        /// Verifies that every call starts from the image given to the constructor. A call used to blur the result of the previous one again.
        /// </summary>
        [Test]
        public void FastGaussianBlur_RepeatedProcessReturnsSameImage() {
            var size = new Size(66, 41);
            byte[] pixels = CreateNoise(size, 0, 256);
            using Bitmap bitmap = CreateBitmap(pixels, size);
            var blur = new FastGaussianBlur(bitmap);

            using Bitmap first = blur.Process(2);
            using Bitmap second = blur.Process(2);

            AssertEqual(GetPixels(second), GetPixels(first), "second call");
        }

        /// <summary>
        /// Verifies the reduction of tiny images, where most pixels are next to a border.
        /// </summary>
        [Test]
        public void ResizeKernel_MatchesReferenceForAllSmallSizes() {
            var random = new Random(1);

            for (int width = 1; width <= 40; width++) {
                for (int height = 1; height <= 40; height++) {
                    foreach (var (name, size, pixels) in CreateImages(new Size(width, height)).Where(_ => random.Next(20) == 0)) {
                        double factor = Math.Max(random.NextDouble(), 1d / Math.Min(width, height));
                        var newSize = new Size((int)Math.Floor(width * factor), (int)Math.Floor(height * factor));
                        byte[] expected = new byte[newSize.Width * newSize.Height];
                        AccordReferenceFilters.ResizeBicubic(pixels, width, height, width, expected, newSize.Width, newSize.Height, newSize.Width, channels: 1);

                        AssertEqual(Reduce(pixels, size, factor), expected, $"{name} {size} to {newSize}");
                    }
                }
            }
        }

        /// <summary>
        /// Verifies half the size, which has code of its own. An odd length still needs the general one.
        /// </summary>
        [Test]
        public void ResizeKernel_MatchesReferenceForHalfTheSize() {
            for (int width = 2; width <= 140; width++) {
                foreach (int height in new[] { 2, 3, 4, 6, 14 }) {
                    foreach (var (name, size, pixels) in new[] {
                        ("noise", new Size(width, height), CreateNoise(new Size(width, height), 0, 256)),
                        ("extremes", new Size(width, height), CreateNoise(new Size(width, height), 0, 2).Select(x => (byte)(x * byte.MaxValue)).ToArray())
                    }) {
                        var newSize = new Size(width / 2, height / 2);
                        byte[] expected = new byte[newSize.Width * newSize.Height];
                        AccordReferenceFilters.ResizeBicubic(pixels, width, height, width, expected, newSize.Width, newSize.Height, newSize.Width, channels: 1);

                        AssertEqual(Reduce(pixels, size, 0.5), expected, $"{name} {size}");
                    }
                }
            }
        }

        /// <summary>
        /// Verifies all column and row weights of common sensor sizes, once with a wide and once with a high image.
        /// </summary>
        [Test]
        public void ResizeKernel_MatchesResizeBicubicForScalesInUse([Values(1553, 3126, 4656, 6224, 6248, 9576, 14208)] int length, [Values(0, 1 / 4d, 1 / 3d, 1 / 2d, 2 / 3d, 1)] double factor) {
            const int narrow = 24;
            factor = factor == 0 ? 1552d / length : factor;

            foreach (Size size in new[] { new Size(length, narrow), new Size(narrow, length) }) {
                foreach (var (name, pixels) in new[] {
                    ("noise", CreateNoise(size, 0, 256)),
                    ("low noise", CreateNoise(size, 50, 53)),
                    ("extremes", CreateNoise(size, 0, 2).Select(x => (byte)(x * byte.MaxValue)).ToArray()),
                    ("flat", Enumerable.Repeat((byte)97, length * narrow).ToArray()),
                    ("white", Enumerable.Repeat(byte.MaxValue, length * narrow).ToArray())
                }) {
                    using Bitmap source = CreateBitmap(pixels, size);
                    using Bitmap expected = new ResizeBicubic((int)Math.Floor(size.Width * factor), (int)Math.Floor(size.Height * factor)).Apply(source);

                    AssertEqual(Reduce(pixels, size, factor), GetPixels(expected), $"{name} {size}");
                }
            }
        }

        /// <summary>
        /// Verifies images made for the largest error. One pixel gets an integer sum on the wrong side of an integer, 95 to 96% of the tolerance
        /// away from it. The error comes from the weights of the columns, once down and once up, and in the last image from those of the rows.
        /// </summary>
        [TestCase(5, 6, new byte[] {
            254, 153, 255, 254, 0,
            0, 120, 0, 0, 0,
            0, 10, 0, 0, 0,
            253, 10, 255, 255, 0,
            0, 0, 0, 0, 0,
            0, 0, 0, 0, 0
        })]
        [TestCase(5, 6, new byte[] {
            0, 229, 0, 0, 0,
            255, 45, 255, 255, 0,
            255, 67, 255, 255, 0,
            3, 10, 0, 1, 0,
            0, 0, 0, 0, 0,
            0, 0, 0, 0, 0
        })]
        [TestCase(6, 5, new byte[] {
            241, 21, 0, 253, 0, 0,
            106, 244, 253, 55, 0, 0,
            255, 0, 0, 244, 0, 0,
            246, 1, 0, 255, 0, 0,
            0, 0, 0, 0, 0, 0
        })]
        public void ResizeKernel_MatchesReferenceNearErrorLimit(int width, int height, byte[] pixels) {
            const int newSize = 3;
            byte[] expected = new byte[newSize * newSize];
            AccordReferenceFilters.ResizeBicubic(pixels, width, height, width, expected, newSize, newSize, newSize, channels: 1);

            Reduce(pixels, new Size(width, height), 0.63).Should().Equal(expected);
        }

        /// <summary>
        /// Verifies that reading the source in strips gives the same image as reducing its full size 8 bit version.
        /// </summary>
        [Test]
        public void ResizeKernel_MatchesReductionOfFullSizeConversion([Values] bool isColor, [Values(0.2, 1 / 3d, 2 / 3d)] double factor) {
            const int width = 1700;
            const int height = 260;
            WpfPixelFormat format = isColor ? PixelFormats.Rgb48 : PixelFormats.Gray16;
            int samplesPerRow = width * format.BitsPerPixel / 16;
            var random = new Random(2);
            ushort[] pixels = Enumerable.Range(0, samplesPerRow * height).Select(_ => (ushort)random.Next(ushort.MaxValue + 1)).ToArray();
            BitmapSource source = BitmapSource.Create(width, height, 96, 96, format, null, pixels, samplesPerRow * sizeof(ushort));
            BitmapSource cropped = new CroppedBitmap(source, new Int32Rect(3, 5, 1601, 151));
            BitmapSource computed = new TransformedBitmap(source, new ScaleTransform(1, -1));

            foreach (BitmapSource image in new[] { source, cropped, computed }) {
                using Bitmap expected = DetectionUtility.ResizeForDetection(GrayConversion.ToGray8(image), 1552, factor);
                using Bitmap actual = ReduceToGray8(image, factor);

                actual.Size.Should().Be(expected.Size);
                actual.PixelFormat.Should().Be(expected.PixelFormat);
                AssertEqual(GetPixels(actual), GetPixels(expected), image.GetType().Name);
            }
        }

        /// <summary>
        /// Verifies the median, which has fewer pixels to choose from at the border.
        /// </summary>
        [Test]
        public void MedianKernel_MatchesReference() {
            var random = new Random(1);

            for (int width = 1; width <= 40; width++) {
                for (int height = 1; height <= 40; height++) {
                    foreach (var (name, size, pixels) in CreateImages(new Size(width, height)).Where(_ => random.Next(20) == 0)) {
                        using Bitmap expected = CreateBitmap(pixels, size);
                        new Median().ApplyInPlace(expected);

                        using Bitmap bitmap = CreateBitmap(pixels, size);
                        MedianKernel.ApplyInPlace(bitmap);

                        AssertEqual(GetPixels(bitmap), GetPixels(expected), $"{name} {size}");
                    }
                }
            }
        }

        private static byte[] Reduce(byte[] pixels, Size size, double factor) {
            ushort[] samples = Array.ConvertAll(pixels, x => (ushort)((x << 8) | (x ^ 0x5A)));
            BitmapSource source = BitmapSource.Create(size.Width, size.Height, 96, 96, PixelFormats.Gray16, null, samples, size.Width * sizeof(ushort));

            using Bitmap reduced = ReduceToGray8(source, factor);
            return GetPixels(reduced);
        }

        private static Bitmap ReduceToGray8(BitmapSource source, double factor) {
            Assume.That(ResizeKernel.IsSupported(source));
            return ResizeKernel.ReduceToGray8(source, factor);
        }

        private static IEnumerable<(string Name, Size Size, byte[] Pixels)> CreateImages(params Size[] sizes) {
            foreach (Size size in sizes) {
                yield return ("black", size, new byte[size.Width * size.Height]);
                yield return ("white", size, Enumerable.Repeat(byte.MaxValue, size.Width * size.Height).ToArray());
                yield return ("noise", size, CreateNoise(size, 0, 256));
                yield return ("low noise", size, CreateNoise(size, 40, 44));
                yield return ("hot pixels", size, CreateNoise(size, 0, 100).Select(x => x == 0 ? byte.MaxValue : (byte)20).ToArray());
                yield return ("bright border", size, Create(size, (x, y) => x == 0 || y == 0 || x == size.Width - 1 || y == size.Height - 1 ? 200 : 60 + (((x * 7) + (y * 3)) % 11)));
                // the largest gradient of a row in the lower half is exactly the smallest one that reaches a threshold of 10
                yield return ("faint step", size, Create(size, (x, y) => x < size.Width / 2 ? 0 : y < size.Height / 2 ? 73 : 3));
                yield return ("stars", size, CreateStars(size, background: 30, noise: 6));
                yield return ("saturated stars", size, CreateStars(size, background: 200, noise: 30));

                for (int angle = 0; angle < 360; angle += 30) {
                    double directionX = Math.Cos(angle * Math.PI / 180);
                    double directionY = Math.Sin(angle * Math.PI / 180);
                    yield return ($"edge {angle}", size, Create(size, (x, y) => ((x - (size.Width / 2)) * directionX) + ((y - (size.Height / 2)) * directionY) > 0 ? 180 : 40));
                    yield return ($"ramp {angle}", size, Create(size, (x, y) => (int)(128 + (9 * (((x - (size.Width / 2)) * directionX) + ((y - (size.Height / 2)) * directionY))))));
                }
            }
        }

        private static byte[] CreateNoise(Size size, int minimum, int maximum) {
            var random = new Random((size.Width * 1000) + size.Height);
            return Create(size, (_, _) => random.Next(minimum, maximum));
        }

        private static byte[] CreateStars(Size size, int background, int noise) {
            var random = new Random((size.Width * 1000) + size.Height);
            var stars = Enumerable.Range(0, (size.Width * size.Height / 300) + 1).Select(_ => (
                X: random.NextDouble() * size.Width,
                Y: random.NextDouble() * size.Height,
                Peak: 20 + (random.NextDouble() * 600),
                Sigma: 0.8 + (random.NextDouble() * 2.5))).ToArray();

            return Create(size, (x, y) => {
                double value = background + random.Next(noise);
                foreach (var star in stars) {
                    double distance = ((x - star.X) * (x - star.X)) + ((y - star.Y) * (y - star.Y));
                    value += star.Peak * Math.Exp(-distance / (2 * star.Sigma * star.Sigma));
                }

                return (int)Math.Min(value, 255);
            });
        }

        private static byte[] Create(Size size, Func<int, int, int> getPixel) {
            var pixels = new byte[size.Width * size.Height];
            for (int i = 0; i < pixels.Length; i++) {
                pixels[i] = (byte)Math.Clamp(getPixel(i % size.Width, i / size.Width), 0, 255);
            }

            return pixels;
        }

        private static byte[] Copy(byte[] pixels, Size size, Rectangle region) {
            var copy = new byte[region.Width * region.Height];
            for (int y = 0; y < region.Height; y++) {
                Array.Copy(pixels, ((region.Y + y) * size.Width) + region.X, copy, y * region.Width, region.Width);
            }

            return copy;
        }

        private static byte[] CreatePinnedCopy(byte[] pixels) {
            byte[] copy = GC.AllocateUninitializedArray<byte>(pixels.Length, pinned: true);
            pixels.CopyTo(copy, 0);
            return copy;
        }

        private static UnmanagedImage WrapMemory(byte[] pinnedMemory, int start, Size size) {
            return new UnmanagedImage(Marshal.UnsafeAddrOfPinnedArrayElement(pinnedMemory, start), size.Width, size.Height, size.Width, PixelFormat.Format8bppIndexed);
        }

        private static Bitmap CreateBitmap(byte[] pixels, Size size) {
            Bitmap bitmap = Accord.Imaging.Image.CreateGrayscaleImage(size.Width, size.Height);
            ForEachRow(bitmap, (y, row) => Marshal.Copy(pixels, y * size.Width, row, size.Width));
            return bitmap;
        }

        private static byte[] GetPixels(Bitmap bitmap) {
            int width = bitmap.Width;
            var pixels = new byte[width * bitmap.Height];
            ForEachRow(bitmap, (y, row) => Marshal.Copy(row, pixels, y * width, width));
            return pixels;
        }

        private static void ForEachRow(Bitmap bitmap, Action<int, IntPtr> action) {
            BitmapData data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadWrite, PixelFormat.Format8bppIndexed);
            try {
                for (int y = 0; y < data.Height; y++) {
                    action(y, data.Scan0 + (y * data.Stride));
                }
            } finally {
                bitmap.UnlockBits(data);
            }
        }

        private static void AssertSameStructures(StructureMap actual, Bitmap image, string because) {
            var blobCounter = new BlobCounter();
            blobCounter.ProcessImage(image);
            var points = new List<Accord.IntPoint>();
            int structure = -1;

            foreach (Blob blob in blobCounter.GetObjectsInformation()) {
                Assert.That(actual.MoveNext(ref structure), Is.True, $"{because}: blob {blob.ID} is missing");

                Rectangle rectangle = actual.GetRectangle(structure);
                actual.GetEdgePoints(structure, rectangle, points);

                Assert.That(rectangle, Is.EqualTo(blob.Rectangle), $"{because}: rectangle of blob {blob.ID}");
                Assert.That(points.SequenceEqual(blobCounter.GetBlobsEdgePoints(blob)), Is.True, $"{because}: edge points of blob {blob.ID}");
            }

            Assert.That(actual.MoveNext(ref structure), Is.False, $"{because}: more structures than blobs");
        }

        private static void AssertEqual(byte[] actual, byte[] expected, string because) {
            if (!actual.AsSpan().SequenceEqual(expected)) {
                int index = Enumerable.Range(0, expected.Length).First(i => actual[i] != expected[i]);
                Assert.Fail($"{because}: byte {index} is {actual[index]} instead of {expected[index]}");
            }
        }
    }
}