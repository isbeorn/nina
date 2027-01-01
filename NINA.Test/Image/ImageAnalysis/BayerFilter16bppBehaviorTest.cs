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
using FluentAssertions;
using NINA.Image.ImageAnalysis;
using NUnit.Framework;
using System;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media.Imaging;

namespace NINA.Test.Image.ImageAnalysis {

    [TestFixture]
    public class BayerFilter16bppBehaviorTest {
        private const ushort Untouched = 0xA5A5;

        private static readonly int[][] Patterns = {
            // The four Bayer layouts, two patterns with green columns, one with green rows and one with green on a single site.
            new int[] { RGB.R, RGB.G, RGB.G, RGB.B },
            new int[] { RGB.B, RGB.G, RGB.G, RGB.R },
            new int[] { RGB.G, RGB.R, RGB.B, RGB.G },
            new int[] { RGB.G, RGB.B, RGB.R, RGB.G },
            new int[] { RGB.G, RGB.R, RGB.G, RGB.B },
            new int[] { RGB.B, RGB.G, RGB.R, RGB.G },
            new int[] { RGB.G, RGB.G, RGB.R, RGB.B },
            new int[] { RGB.R, RGB.G, RGB.B, RGB.R }
        };

        [Test]
        [TestCaseSource(nameof(Patterns))]
        public void AllSizesAndSaveOptions_MatchReference(int p00, int p01, int p10, int p11) {
            var pattern = new int[,] { { p00, p01 }, { p10, p11 } };
            var random = new Random(4711);

            foreach (int width in Enumerable.Range(2, 25).Concat(new[] { 63, 64, 65, 66 })) {
                foreach (int height in new[] { 2, 3, 4, 7 }) {
                    for (int content = 0; content < 6; content++) {
                        for (int options = 0; options < 8; options++) {
                            int sourceStride = width + (width & 1) + (options & 2);
                            int targetStride = 3 * width + (width & 1) + (options & 2);
                            var source = CreateSource(random, content, width, height, sourceStride);
                            var filter = new BayerFilter16bpp {
                                BayerPattern = pattern,
                                SaveColorChannels = (options & 1) != 0,
                                SaveLumChannel = (options & 2) != 0,
                                PerformDemosaicing = (options & 4) == 0
                            };

                            ushort[] rgb = Apply(filter, source, width, height, sourceStride, targetStride);

                            AssertMatchesReference(filter, rgb, source, width, height, sourceStride, targetStride, $"{width}x{height} content {content} options {options}");
                        }
                    }
                }
            }
        }

        [Test]
        [TestCaseSource(nameof(Patterns))]
        public void FrameBetweenInaccessiblePages_IsProcessedInBounds(int p00, int p01, int p10, int p11) {
            // An access outside the frame ends the test process with an AccessViolationException.
            var random = new Random(4711);
            using var sourcePage = new GuardedPage();
            using var targetPage = new GuardedPage();

            foreach (int width in Enumerable.Range(2, 19)) {
                foreach (int height in Enumerable.Range(2, 4)) {
                    foreach (bool atEnd in new[] { false, true }) {
                        var source = CreateSource(random, 0, width, height, width);
                        var rgb = new ushort[3 * width * height];
                        var filter = new BayerFilter16bpp {
                            BayerPattern = new int[,] { { p00, p01 }, { p10, p11 } },
                            SaveColorChannels = true,
                            SaveLumChannel = true
                        };

                        IntPtr sourcePointer = sourcePage.Locate(source.Length * 2, atEnd);
                        IntPtr targetPointer = targetPage.Locate(rgb.Length * 2, atEnd);
                        Marshal.Copy((short[])(object)source, 0, sourcePointer, source.Length);

                        filter.Apply(
                            new UnmanagedImage(sourcePointer, width, height, width * 2, PixelFormat.Format16bppGrayScale),
                            new UnmanagedImage(targetPointer, width, height, width * 6, PixelFormat.Format48bppRgb));

                        Marshal.Copy(targetPointer, (short[])(object)rgb, 0, rgb.Length);
                        AssertMatchesReference(filter, rgb, source, width, height, width, 3 * width, $"{width}x{height}");
                    }
                }
            }
        }

        [Test]
        public void PatternWithoutAColor_IsStillRejected() {
            var filter = new BayerFilter16bpp { BayerPattern = new int[,] { { RGB.R, RGB.G }, { RGB.G, RGB.R } }, SaveLumChannel = true };

            Action act = () => Apply(filter, new ushort[] { 1, 2, 3, 4 }, 2, 2, 2, 6);

            act.Should().Throw<DivideByZeroException>();
        }

        [Test]
        public void EveryGreenSum_IsDividedLikeAnInteger() {
            // Each 4x4 cell holds one possible sum of the five green samples around a green site.
            const int cells = 573;
            const int size = cells * 4;
            var source = new ushort[size * size];

            for (int sum = 0; sum <= 5 * ushort.MaxValue; sum++) {
                int center = (sum / cells * 4 + 1) * size + sum % cells * 4 + 2;
                int[] samples = { center, center - size - 1, center - size + 1, center + size - 1, center + size + 1 };

                for (int i = 0; i < samples.Length; i++) {
                    source[samples[i]] = (ushort)((sum + i) / 5);
                }
            }

            var filter = new BayerFilter16bpp { BayerPattern = new int[,] { { RGB.R, RGB.G }, { RGB.G, RGB.B } }, SaveLumChannel = true };
            ushort[] rgb = Apply(filter, source, size, size, size, 3 * size);

            for (int sum = 0; sum <= 5 * ushort.MaxValue; sum++) {
                int center = (sum / cells * 4 + 1) * size + sum % cells * 4 + 2;

                if (rgb[center * 3 + RGB.G] != sum / 5) {
                    Assert.Fail($"Sum {sum} gave {rgb[center * 3 + RGB.G]}");
                }
            }
        }

        [Test]
        public void EveryLuminanceSum_IsDividedLikeAnInteger() {
            // Each 4x4 cell is flat per color, so the pixel inside averages exactly one red, green and blue value.
            const int cells = 444;
            const int size = cells * 4;
            var source = new ushort[size * size];

            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    int sum = Math.Min(y / 4 * cells + x / 4, 3 * ushort.MaxValue);
                    int color = (y & 1) + (x & 1);
                    source[y * size + x] = (ushort)((sum + color) / 3);
                }
            }

            var filter = new BayerFilter16bpp { BayerPattern = new int[,] { { RGB.R, RGB.G }, { RGB.G, RGB.B } }, SaveLumChannel = true };
            Apply(filter, source, size, size, size, 3 * size);

            for (int sum = 0; sum <= 3 * ushort.MaxValue; sum++) {
                for (int site = 1; site <= 2; site++) {
                    int index = (sum / cells * 4 + 1) * size + sum % cells * 4 + site;

                    if (filter.LRGBArrays.Lum[index] != sum / 3) {
                        Assert.Fail($"Sum {sum} gave {filter.LRGBArrays.Lum[index]}");
                    }
                }
            }
        }

        /// <summary>
        /// More threads hardly shorten it, but they cost CPU time and take cores from the controls of the application
        /// </summary>
        [Test]
        public void Process_ManyCpus_UsesFewThreads() {
            const int width = 4096;
            const int height = 1024;
            var source = BitmapSource.Create(width, height, 96, 96, System.Windows.Media.PixelFormats.Gray16, null, new ushort[width * height], width * 2);
            source.Freeze();
            var filter = new BayerFilter16bpp { BayerPattern = new int[,] { { RGB.R, RGB.G }, { RGB.G, RGB.B } } };
            var counterLock = new Lock();
            int active = 0;
            int mostActive = 0;

            filter.Process(source, delegate {
                lock (counterLock) {
                    active++;
                    mostActive = Math.Max(mostActive, active);
                }

                Thread.Yield();
                lock (counterLock) {
                    active--;
                }
            });

            mostActive.Should().BeInRange(1, 5);
        }

        private static ushort[] CreateSource(Random random, int content, int width, int height, int stride) {
            var source = new ushort[stride * height];
            Array.Fill(source, Untouched);

            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    bool border = x == 0 || y == 0 || x == width - 1 || y == height - 1;
                    source[y * stride + x] = content switch {
                        0 => (ushort)random.Next(65536),
                        1 => 0,
                        2 => ushort.MaxValue,
                        3 => (ushort)random.Next(65530, 65536),
                        4 => (ushort)(random.Next(2) * 65535),
                        _ => (ushort)(border && random.Next(4) == 0 ? 65535 : 1000 + random.Next(50))
                    };
                }
            }

            return source;
        }

        // The average of all samples of a color in the 3x3 window, or the bare sample if demosaicing is off.
        private static void AssertMatchesReference(
            BayerFilter16bpp filter,
            ushort[] rgb,
            ushort[] source,
            int width,
            int height,
            int sourceStride,
            int targetStride,
            string because) {
            var expected = new ushort[rgb.Length];
            Array.Fill(expected, Untouched);
            var planes = Enumerable.Range(0, 4).Select(_ => new ushort[width * height]).ToArray();
            int reach = filter.PerformDemosaicing ? 1 : 0;

            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    var sums = new int[3];
                    var counts = new int[3];

                    for (int ny = Math.Max(0, y - reach); ny <= Math.Min(height - 1, y + reach); ny++) {
                        for (int nx = Math.Max(0, x - reach); nx <= Math.Min(width - 1, x + reach); nx++) {
                            int channel = filter.BayerPattern[ny & 1, nx & 1];
                            sums[channel] += source[ny * sourceStride + nx];
                            counts[channel]++;
                        }
                    }

                    for (int channel = 0; channel < 3; channel++) {
                        var value = (ushort)(sums[channel] / Math.Max(1, counts[channel]));
                        expected[y * targetStride + x * 3 + channel] = value;
                        planes[channel][y * width + x] = value;
                    }

                    planes[3][y * width + x] = (ushort)((planes[0][y * width + x] + planes[1][y * width + x] + planes[2][y * width + x]) / 3.0);
                }
            }

            AssertEqual(rgb, expected, "image", because);

            if (!filter.SaveColorChannels && !filter.SaveLumChannel) {
                filter.LRGBArrays.Should().BeNull(because);
                return;
            }

            var empty = Array.Empty<ushort>();
            AssertEqual(filter.LRGBArrays.Red, filter.SaveColorChannels ? planes[RGB.B] : empty, "Red", because);
            AssertEqual(filter.LRGBArrays.Green, filter.SaveColorChannels ? planes[RGB.G] : empty, "Green", because);
            AssertEqual(filter.LRGBArrays.Blue, filter.SaveColorChannels ? planes[RGB.R] : empty, "Blue", because);
            AssertEqual(filter.LRGBArrays.Lum, filter.SaveLumChannel ? planes[3] : empty, "Lum", because);
        }

        private static void AssertEqual(ushort[] actual, ushort[] expected, string what, string because) {
            if (!actual.AsSpan().SequenceEqual(expected)) {
                actual.Should().Equal(expected, $"{what} must match for {because}");
            }
        }

        private static ushort[] Channel(ushort[] rgb, int channel, int pixelCount) {
            return Enumerable.Range(0, pixelCount).Select(i => rgb[i * 3 + channel]).ToArray();
        }

        // Strides are in 16 bit words.
        private static ushort[] Apply(BayerFilter16bpp filter, ushort[] source, int width, int height, int sourceStride, int targetStride) {
            var target = new ushort[targetStride * height];
            Array.Fill(target, Untouched);

            var sourceHandle = GCHandle.Alloc(source, GCHandleType.Pinned);
            var targetHandle = GCHandle.Alloc(target, GCHandleType.Pinned);
            try {
                filter.Apply(
                    new UnmanagedImage(sourceHandle.AddrOfPinnedObject(), width, height, sourceStride * 2, PixelFormat.Format16bppGrayScale),
                    new UnmanagedImage(targetHandle.AddrOfPinnedObject(), width, height, targetStride * 2, PixelFormat.Format48bppRgb));
            } finally {
                sourceHandle.Free();
                targetHandle.Free();
            }

            return target;
        }

        // One usable page of memory with an inaccessible page on either side.
        private sealed class GuardedPage : IDisposable {
            private const uint MemCommit = 0x1000;
            private const uint MemReserve = 0x2000;
            private const uint MemRelease = 0x8000;
            private const uint PageNoAccess = 0x01;
            private const uint PageReadWrite = 0x04;

            private readonly IntPtr reserved;

            public GuardedPage() {
                reserved = VirtualAlloc(IntPtr.Zero, 3 * Environment.SystemPageSize, MemReserve, PageNoAccess);
                VirtualAlloc(reserved + Environment.SystemPageSize, Environment.SystemPageSize, MemCommit, PageReadWrite).Should().NotBe(IntPtr.Zero);
            }

            public IntPtr Locate(int byteCount, bool atEnd) {
                return reserved + (atEnd ? 2 * Environment.SystemPageSize - byteCount : Environment.SystemPageSize);
            }

            public void Dispose() {
                VirtualFree(reserved, 0, MemRelease);
            }

            [DllImport("kernel32.dll")]
            private static extern IntPtr VirtualAlloc(IntPtr address, nint size, uint allocationType, uint protection);

            [DllImport("kernel32.dll")]
            private static extern bool VirtualFree(IntPtr address, nint size, uint freeType);
        }
    }
}
