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

namespace NINA.Test.Image.ImageAnalysis {

    /// <summary>
    /// Compares the optimized filters of the Accord.Imaging fork byte for byte with <see cref="AccordReferenceFilters"/>.
    /// Row padding is filled with a marker and part of the comparison, so writes outside of the image are detected as well.
    /// </summary>
    [TestFixture]
    public class AccordFilterEquivalenceTest {
        private const byte Padding = 0xA5;

        private static readonly string[] Patterns = { "Noise", "LowNoise", "Extremes", "Flat", "Black", "White", "Gradient", "Stars" };

        [Test]
        public void ResizeBicubic_MatchesReference(
            [Values(PixelFormat.Format8bppIndexed, PixelFormat.Format24bppRgb, PixelFormat.Format32bppRgb, PixelFormat.Format32bppArgb)] PixelFormat format,
            [ValueSource(nameof(Patterns))] string pattern) {
            int channels = Channels(format);
            (int Width, int Height, int NewWidth, int NewHeight)[] sizes = {
                (97, 65, 48, 32), (96, 64, 24, 16), (96, 66, 64, 44), (96, 66, 32, 22), (101, 67, 33, 22), (97, 65, 64, 43),
                (155, 5, 154, 4), (40, 30, 40, 30), (13, 9, 31, 25), (3, 3, 2, 2), (2, 1, 5, 4), (1, 1, 3, 3), (50, 1, 7, 1), (1, 50, 1, 7)
            };

            foreach (var size in sizes) {
                int srcStride = Stride(size.Width * channels);
                int dstStride = Stride(size.NewWidth * channels);
                byte[] source = Create(pattern, size.Width * channels, size.Height, srcStride);
                byte[] expected = Filled(dstStride * size.NewHeight);
                AccordReferenceFilters.ResizeBicubic(source, size.Width, size.Height, srcStride, expected, size.NewWidth, size.NewHeight, dstStride, channels);

                byte[] actual = Filled(expected.Length);
                Pinned(source, src => Pinned(actual, dst => new ResizeBicubic(size.NewWidth, size.NewHeight).Apply(
                    new UnmanagedImage(src, size.Width, size.Height, srcStride, format),
                    new UnmanagedImage(dst, size.NewWidth, size.NewHeight, dstStride, format))));

                AssertSame(actual, expected, $"{size} {pattern}");
            }
        }

        // Sums that are so close to an integer that weights rounded to 22 bits end up on the other side of it.
        // The error is close to the highest possible one, so this fails with a smaller safety margin.
        [TestCase(5, 13, 6, 18, 13, 6, 39, new byte[] { 55, 245, 255, 49, 255, 255, 255, 210, 255, 255, 0, 255, 0, 255, 255, 0 })]
        [TestCase(21, 13, 6, 21, 13, 6, 37, new byte[] { 0, 255, 255, 0, 255, 0, 255, 255, 255, 255, 197, 255, 0, 255, 255, 30 })]
        [TestCase(21, 20, 17, 7, 20, 9, 248, new byte[] { 245, 0, 0, 255, 255, 255, 250, 0, 255, 207, 255, 0, 0, 255, 216, 255 })]
        [TestCase(7, 20, 11, 7, 20, 9, 251, new byte[] { 214, 50, 0, 255, 255, 255, 255, 0, 236, 214, 255, 0, 0, 255, 255, 223 })]
        public void ResizeBicubic_SumsNextToAnIntegerMatchReference(int width, int newWidth, int x, int height, int newHeight, int y, int expectedValue, byte[] neighbors) {
            int srcStride = Stride(width);
            int dstStride = Stride(newWidth);
            int left = (int)((double)x * width / newWidth - 0.5) - 1;
            int top = (int)((double)y * height / newHeight - 0.5) - 1;
            byte[] source = Create("Flat", width, height, srcStride);

            for (int i = 0; i < neighbors.Length; i++) {
                source[(top + i / 4) * srcStride + left + i % 4] = neighbors[i];
            }

            byte[] expected = Filled(dstStride * newHeight);
            AccordReferenceFilters.ResizeBicubic(source, width, height, srcStride, expected, newWidth, newHeight, dstStride, 1);
            expected[y * dstStride + x].Should().Be((byte)expectedValue);

            byte[] actual = Filled(expected.Length);
            Pinned(source, src => Pinned(actual, dst => new ResizeBicubic(newWidth, newHeight).Apply(
                new UnmanagedImage(src, width, height, srcStride, PixelFormat.Format8bppIndexed),
                new UnmanagedImage(dst, newWidth, newHeight, dstStride, PixelFormat.Format8bppIndexed))));

            AssertSame(actual, expected, $"{width}x{height} to {newWidth}x{newHeight}");
        }

        [Test]
        public void Convolution_8BitChannelsMatchReference(
            [Values(PixelFormat.Format8bppIndexed, PixelFormat.Format24bppRgb, PixelFormat.Format32bppArgb)] PixelFormat format,
            [Values] bool processAlpha,
            [Values] bool dynamicDivisor) {
            int channels = Channels(format);

            foreach (string pattern in new[] { "Noise", "Flat", "Stars" }) {
                foreach (var (width, height, rect) in Regions()) {
                    int stride = Stride(width * channels);
                    byte[] source = Create(pattern, width * channels, height, stride);

                    foreach (var filter in ConvolutionFilters(processAlpha, dynamicDivisor)) {
                        int[] samples = Array.ConvertAll(source, value => (int)value);
                        int[] result = (int[])samples.Clone();
                        AccordReferenceFilters.Convolution(samples, result, stride, channels, processAlpha, rect, filter.Kernel, filter.Divisor, filter.Threshold, dynamicDivisor, byte.MaxValue);
                        byte[] expected = Array.ConvertAll(result, value => (byte)value);

                        AssertSame(ApplyInPlace(source, width, height, stride, format, rect, filter), expected, Describe(filter, width, height, rect, pattern));
                    }
                }
            }
        }

        [Test]
        public void Convolution_16BitChannelsMatchReference(
            [Values(PixelFormat.Format16bppGrayScale, PixelFormat.Format48bppRgb, PixelFormat.Format64bppArgb)] PixelFormat format,
            [Values] bool processAlpha,
            [Values] bool dynamicDivisor) {
            int channels = Channels(format);

            foreach (string pattern in new[] { "Noise", "White" }) {
                foreach (var (width, height, rect) in Regions()) {
                    int stride = Stride(width * channels * 2);
                    byte[] source = Create(pattern, width * channels * 2, height, stride);

                    foreach (var filter in ConvolutionFilters(processAlpha, dynamicDivisor)) {
                        int[] samples = Array.ConvertAll(MemoryMarshal.Cast<byte, ushort>(source).ToArray(), value => (int)value);
                        int[] result = (int[])samples.Clone();
                        AccordReferenceFilters.Convolution(samples, result, stride / 2, channels, processAlpha, rect, filter.Kernel, filter.Divisor, filter.Threshold, dynamicDivisor, ushort.MaxValue);
                        byte[] expected = MemoryMarshal.AsBytes<ushort>(Array.ConvertAll(result, value => (ushort)value)).ToArray();

                        AssertSame(ApplyInPlace(source, width, height, stride, format, rect, filter), expected, Describe(filter, width, height, rect, pattern));
                    }
                }
            }
        }

        private static IEnumerable<(int Width, int Height, Rectangle Rect)> Regions() {
            foreach (var (width, height) in new[] { (1, 1), (2, 3), (3, 3), (4, 5), (7, 4), (12, 9), (19, 17), (45, 23) }) {
                yield return (width, height, new Rectangle(0, 0, width, height));
            }

            yield return (45, 23, new Rectangle(3, 2, 33, 17));
            yield return (45, 23, new Rectangle(44, 22, 1, 1));
            yield return (45, 23, new Rectangle(21, 0, 24, 5));
        }

        private static IEnumerable<Convolution> ConvolutionFilters(bool processAlpha, bool dynamicDivisor) {
            int[,] emboss = { { -2, -1, 0 }, { -1, 1, 1 }, { 0, 1, 2 } };
            int[,] sobel = { { -1, -2, 0, 2, 1 }, { -2, -4, 0, 4, 2 }, { 0, 0, 0, 0, 0 }, { 2, 4, 0, -4, -2 }, { 1, 2, 0, -2, -1 } };
            int[,] overflowingProducts = { { 90000000, 7, 0 }, { -3, 70000, 5 }, { 0, -80000000, 11 } };
            int[,] overflowingSums = { { 30000, 0, 0 }, { 0, 20000, 0 }, { 0, 0, 25000 } };
            int[,] lowestInteger = { { 0, 0, 0 }, { 0, -(1 << 30), 0 }, { 0, 0, 0 } };

            Convolution[] filters = {
                new GaussianBlur(1.4, 5),
                new Convolution(DetectionUtility.LaplacianOfGaussianKernel(7, 1.0)),
                new Convolution(emboss) { Threshold = 40 },
                new Convolution(sobel, -3) { Threshold = -7 },
                new Convolution(emboss, int.MinValue) { Threshold = int.MaxValue },
                new Convolution(new int[3, 3]),
                new Convolution(overflowingProducts, 1000),
                new Convolution(overflowingSums, 900),
                new Convolution(lowestInteger, -1)
            };

            foreach (var filter in filters) {
                filter.ProcessAlpha = processAlpha;
                filter.DynamicDivisorForEdges = dynamicDivisor;
            }

            return filters;
        }

        private static string Describe(Convolution filter, int width, int height, Rectangle rect, string pattern) {
            return $"{width}x{height} {rect} {pattern}, kernel size {filter.Kernel.GetLength(0)}, divisor {filter.Divisor}, threshold {filter.Threshold}";
        }

        private static int Channels(PixelFormat format) {
            return format switch {
                PixelFormat.Format8bppIndexed or PixelFormat.Format16bppGrayScale => 1,
                PixelFormat.Format24bppRgb or PixelFormat.Format48bppRgb => 3,
                _ => 4
            };
        }

        private static int Stride(int bytesPerRow) {
            return (bytesPerRow + 3) / 4 * 4 + 4;
        }

        private static byte[] Filled(int length) {
            var data = new byte[length];
            Array.Fill(data, Padding);
            return data;
        }

        private static byte[] Create(string pattern, int bytesPerRow, int height, int stride) {
            byte[] data = Filled(stride * height);
            var random = new Random(bytesPerRow * 31 + height);

            for (int y = 0; y < height; y++) {
                for (int x = 0; x < bytesPerRow; x++) {
                    data[y * stride + x] = pattern switch {
                        "Noise" => (byte)random.Next(256),
                        "LowNoise" => (byte)(40 + random.Next(4)),
                        "Extremes" => (byte)(random.Next(2) * 255),
                        "Flat" => 77,
                        "Black" => 0,
                        "White" => 255,
                        "Gradient" => (byte)(x * 5 + y * 3),
                        // saturated spots on a dark sky, also on the borders and in the corners
                        "Stars" => (x % 17 < 5 && y % 13 < 4) ? (byte)255 : (byte)(random.Next(20) == 0 ? 30 : 0),
                        _ => throw new ArgumentOutOfRangeException(nameof(pattern))
                    };
                }
            }

            return data;
        }

        private static byte[] ApplyInPlace(byte[] source, int width, int height, int stride, PixelFormat format, Rectangle rect, IInPlacePartialFilter filter) {
            byte[] data = (byte[])source.Clone();
            Pinned(data, pointer => filter.ApplyInPlace(new UnmanagedImage(pointer, width, height, stride, format), rect));
            return data;
        }

        private static void Pinned(byte[] data, Action<IntPtr> action) {
            GCHandle handle = GCHandle.Alloc(data, GCHandleType.Pinned);

            try {
                action(handle.AddrOfPinnedObject());
            } finally {
                handle.Free();
            }
        }

        private static void AssertSame(byte[] actual, byte[] expected, string because) {
            // element wise assertions are too slow for this amount of data
            int difference = actual.AsSpan().CommonPrefixLength(expected);

            if (difference < expected.Length) {
                Assert.Fail($"Byte {difference} is {actual[difference]} instead of {expected[difference]}: {because}");
            }

            actual.Length.Should().Be(expected.Length);
        }
    }
}
