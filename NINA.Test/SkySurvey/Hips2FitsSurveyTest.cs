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
using NINA.WPF.Base.SkySurvey;
using NUnit.Framework;
using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.Test.SkySurvey {

    [TestFixture]
    public class Hips2FitsSurveyTest {
        private static readonly PixelFormat[] formats = [PixelFormats.Bgr32, PixelFormats.Bgr24, PixelFormats.Gray8];

        [TestCaseSource(nameof(formats))]
        public void ConvertBitmapTo96DPI_KeepsThePixelsAndAllocatesOneImage(PixelFormat format) {
            const int width = 403;
            const int height = 301;
            int stride = (width * format.BitsPerPixel + 7) / 8;
            byte[] pixels = new byte[stride * height];
            new Random(1).NextBytes(pixels);
            BitmapSource source = BitmapSource.Create(width, height, 72, 72, format, null, pixels, stride);

            long before = GC.GetAllocatedBytesForCurrentThread();
            BitmapSource converted = Hips2FitsSurvey.ConvertBitmapTo96DPI(source);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            byte[] convertedPixels = new byte[pixels.Length];
            converted.CopyPixels(convertedPixels, stride, 0);
            converted.DpiX.Should().Be(96);
            converted.DpiY.Should().Be(96);
            converted.Format.Should().Be(format);
            convertedPixels.Should().Equal(pixels);
            allocated.Should().BeLessThan(2 * pixels.Length);
        }
    }
}
