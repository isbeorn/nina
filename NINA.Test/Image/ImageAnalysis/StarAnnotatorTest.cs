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
using NINA.Image.ImageAnalysis;
using NUnit.Framework;
using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using PixelFormats = System.Windows.Media.PixelFormats;

namespace NINA.Test.Image.ImageAnalysis {

    [TestFixture]
    public class StarAnnotatorTest {
        private const int Width = 640;
        private const int Height = 480;

        /// <summary>
        /// Autofocus annotates an exposure while the one before it can still be in work. GDI+ objects must not be used by two threads at once.
        /// </summary>
        [Test]
        public async Task GetAnnotatedImage_ConcurrentCalls_CreateTheSameImage() {
            BitmapSource image = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Gray8, null, new byte[Width * Height], Width);
            image.Freeze();
            byte[] expected = await Annotate(image);

            byte[][] actual = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Annotate(image)));

            expected.Should().Contain(value => value > 0);
            actual.Should().OnlyContain(pixels => IsSame(pixels, expected));
        }

        private static bool IsSame(byte[] pixels, byte[] expected) {
            return pixels.AsSpan().SequenceEqual(expected);
        }

        private static async Task<byte[]> Annotate(BitmapSource image) {
            var random = new Random(1);
            var result = new StarDetectionResult {
                StarList = Enumerable.Range(0, 200).Select(_ => {
                    int x = random.Next(20, Width - 40);
                    int y = random.Next(20, Height - 40);
                    return new DetectedStar { BoundingBox = new Rectangle(x, y, 12, 12), Position = new Accord.Point(x + 6, y + 6), HFR = 1 + (3 * random.NextDouble()) };
                }).ToList()
            };
            var parameters = new StarDetectionParams { UseROI = true, InnerCropRatio = 0.4, OuterCropRatio = 0.8 };

            BitmapSource annotated = await new StarAnnotator().GetAnnotatedImage(parameters, result, image);
            int stride = annotated.PixelWidth * annotated.Format.BitsPerPixel / 8;
            byte[] pixels = new byte[stride * annotated.PixelHeight];
            annotated.CopyPixels(pixels, stride, 0);
            return pixels;
        }
    }
}