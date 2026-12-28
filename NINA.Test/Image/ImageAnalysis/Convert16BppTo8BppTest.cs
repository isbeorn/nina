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
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AccordImage = Accord.Imaging.Image;
using Bitmap = System.Drawing.Bitmap;

namespace NINA.Test.Image.ImageAnalysis {

    [TestFixture]
    public class Convert16BppTo8BppTest {

        /// <summary>
        /// The conversion reads bitmaps in memory in strips. The result has to be the same as that of the Accord filter for the whole image.
        /// </summary>
        [Test]
        public void Gray16_MatchesAccordConversion(
            [Values(1, 3, 16, 33, 2101, 70001)] int width,
            [Values(1, 2, 71)] int height) {
            AssertMatchesAccord(CreateGray16(width, height));
        }

        [Test]
        public void SourceThatIsNotCached_MatchesAccordConversion() {
            AssertMatchesAccord(new CroppedBitmap(CreateGray16(300, 200), new Int32Rect(7, 9, 251, 180)));
        }

        [Test]
        public void RowsWiderThanTheSourceStride_AreStillRejected() {
            var source = BitmapSource.Create(4, 2, 96, 96, PixelFormats.Rgb48, null, new ushort[24], 24);

            Action convert = () => ImageUtility.Convert16BppTo8Bpp(source);

            convert.Should().Throw<ArgumentException>();
        }

        private static void AssertMatchesAccord(BitmapSource source) {
            using var copy = ImageUtility.BitmapFromSource(source);
            using var expected = AccordImage.Convert16bppTo8bpp(copy);

            using var actual = ImageUtility.Convert16BppTo8Bpp(source);

            actual.Size.Should().Be(expected.Size);
            actual.PixelFormat.Should().Be(expected.PixelFormat);
            actual.HorizontalResolution.Should().Be(expected.HorizontalResolution);
            actual.VerticalResolution.Should().Be(expected.VerticalResolution);
            actual.Palette.Flags.Should().Be(expected.Palette.Flags);
            actual.Palette.Entries.Should().Equal(expected.Palette.Entries);
            ReadBytes(actual).AsSpan().SequenceEqual(ReadBytes(expected)).Should().BeTrue("all pixels have to be equal");
        }

        private static BitmapSource CreateGray16(int width, int height) {
            var random = new Random(width + height);
            var pixels = Enumerable.Range(0, width * height).Select(_ => (ushort)random.Next(ushort.MaxValue + 1)).ToArray();
            var source = BitmapSource.Create(width, height, 96, 96, PixelFormats.Gray16, null, pixels, width * sizeof(ushort));
            source.Freeze();
            return source;
        }

        /// <summary>
        /// Returns whole rows, including their padding
        /// </summary>
        private static byte[] ReadBytes(Bitmap bitmap) {
            var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, bitmap.PixelFormat);
            try {
                var bytes = new byte[data.Stride * data.Height];
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                return bytes;
            } finally {
                bitmap.UnlockBits(data);
            }
        }
    }
}
