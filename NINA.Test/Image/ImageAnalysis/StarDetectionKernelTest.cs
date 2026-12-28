#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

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
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

namespace NINA.Test.Image.ImageAnalysis {

    /// <summary>
    /// Covers the filters that prepare an image for star detection.
    /// </summary>
    [TestFixture]
    public class StarDetectionKernelTest {
        private const byte LowThreshold = 10;
        private const byte HighThreshold = 80;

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

        private static byte[] CreateNoise(Size size, int minimum, int maximum) {
            var random = new Random((size.Width * 1000) + size.Height);
            return Create(size, (_, _) => random.Next(minimum, maximum));
        }

        private static byte[] Create(Size size, Func<int, int, int> getPixel) {
            var pixels = new byte[size.Width * size.Height];
            for (int i = 0; i < pixels.Length; i++) {
                pixels[i] = (byte)Math.Clamp(getPixel(i % size.Width, i / size.Width), 0, 255);
            }

            return pixels;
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

        private static void AssertEqual(byte[] actual, byte[] expected, string because) {
            if (!actual.AsSpan().SequenceEqual(expected)) {
                int index = Enumerable.Range(0, expected.Length).First(i => actual[i] != expected[i]);
                Assert.Fail($"{because}: byte {index} is {actual[index]} instead of {expected[index]}");
            }
        }
    }
}