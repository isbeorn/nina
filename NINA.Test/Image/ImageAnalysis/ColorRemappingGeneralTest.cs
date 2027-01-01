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
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

namespace NINA.Test.Image.ImageAnalysis {

    [TestFixture]
    public class ColorRemappingGeneralTest {
        private static readonly ushort[] RedMap = CreateMap(3, 1000);
        private static readonly ushort[] GreenMap = CreateMap(5, 2000);
        private static readonly ushort[] BlueMap = CreateMap(7, 3000);

        [Test]
        public void ApplyInPlace_MapsEveryPixelOfEveryRow(
            [Values(PixelFormat.Format16bppGrayScale, PixelFormat.Format48bppRgb)] PixelFormat format,
            [Values(1, 2, 3, 8, 33)] int width,
            [Values(1, 2, 9)] int height) {
            AssertMapped(format, width, height, new Rectangle(0, 0, width, height));
        }

        [TestCase(PixelFormat.Format16bppGrayScale, 3, 2, 5, 4)]
        [TestCase(PixelFormat.Format16bppGrayScale, 0, 5, 33, 3)]
        [TestCase(PixelFormat.Format48bppRgb, 3, 2, 5, 4)]
        [TestCase(PixelFormat.Format48bppRgb, 0, 0, 32, 9)]
        public void ApplyInPlace_WithRectangle_MapsOnlyThePixelsInside(PixelFormat format, int x, int y, int width, int height) {
            AssertMapped(format, 33, 9, new Rectangle(x, y, width, height));
        }

        private static void AssertMapped(PixelFormat format, int width, int height, Rectangle rect) {
            var channels = format == PixelFormat.Format48bppRgb ? 3 : 1;
            var filter = channels == 3 ? new ColorRemappingGeneral(RedMap, GreenMap, BlueMap) : new ColorRemappingGeneral(GreenMap);
            using var image = UnmanagedImage.Create(width, height, format);
            var stride = image.Stride / sizeof(ushort);
            var source = CreateSamples(stride * height);
            Marshal.Copy(source, 0, image.ImageData, source.Length);

            filter.ApplyInPlace(image, rect);

            var expected = (short[])source.Clone();
            for (var y = rect.Top; y < rect.Bottom; y++) {
                for (var x = rect.Left; x < rect.Right; x++) {
                    for (var channel = 0; channel < channels; channel++) {
                        var index = (y * stride) + (x * channels) + channel;
                        expected[index] = (short)GetMap(channels, channel)[(ushort)source[index]];
                    }
                }
            }

            var actual = new short[source.Length];
            Marshal.Copy(image.ImageData, actual, 0, actual.Length);
            actual.Should().Equal(expected);
        }

        private static ushort[] GetMap(int channels, int channel) {
            if (channels == 1 || channel == RGB.G) {
                return GreenMap;
            }

            return channel == RGB.R ? RedMap : BlueMap;
        }

        private static ushort[] CreateMap(int factor, int offset) {
            return Enumerable.Range(0, ushort.MaxValue + 1).Select(value => (ushort)((value * factor) + offset)).ToArray();
        }

        private static short[] CreateSamples(int count) {
            var random = new Random(count);
            return Enumerable.Range(0, count).Select(_ => (short)random.Next(ushort.MaxValue + 1)).ToArray();
        }
    }
}
