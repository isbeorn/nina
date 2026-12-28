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
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.Test.Image.ImageAnalysis {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class DisplayBitmapTest {

        [Test]
        public void Get_CopyFails_ReturnsImage() {
            var image = new FailingBitmap(failures: 1);
            image.Freeze();
            DisplayBitmap.NeedsCopy(image).Should().BeTrue();

            BitmapSource result = DisplayBitmap.Get(image);

            result.Should().BeSameAs(image, "WPF can still convert the image itself");
        }

        /// <summary>
        /// A gray image that runs out of memory for the first copies of its pixels.
        /// </summary>
        internal class FailingBitmap : BitmapSource {
            private readonly BitmapSource pixels = Create(4, 4, 96, 96, PixelFormats.Gray16, null, new ushort[16], 8);
            private int failures;

            public FailingBitmap(int failures) {
                this.failures = failures;
                pixels.Freeze();
            }

            public override PixelFormat Format => pixels.Format;

            public override int PixelWidth => pixels.PixelWidth;

            public override int PixelHeight => pixels.PixelHeight;

            public override double DpiX => pixels.DpiX;

            public override double DpiY => pixels.DpiY;

            public override BitmapPalette? Palette => null;

            public override void CopyPixels(Int32Rect sourceRect, Array target, int stride, int offset) {
                if (failures > 0) {
                    failures--;
                    throw new OutOfMemoryException();
                }

                pixels.CopyPixels(sourceRect, target, stride, offset);
            }

            protected override Freezable CreateInstanceCore() {
                return new FailingBitmap(failures);
            }
        }
    }
}
