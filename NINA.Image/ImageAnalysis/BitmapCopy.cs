#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System.Windows.Media.Imaging;

namespace NINA.Image.ImageAnalysis {

    internal static class BitmapCopy {

        /// <summary>
        /// Copies the pixels of a scaled, cropped or converted bitmap into a frozen one that no longer needs its source.
        /// CachedBitmap and BitmapFrame would keep the full image alive. WriteableBitmap, RenderTargetBitmap and visuals
        /// would create a media context, which WPF keeps after a worker thread has ended.
        /// </summary>
        /// <param name="dpi">Resolution of the copy, or null for the one of the source</param>
        public static BitmapSource Create(BitmapSource source, double? dpi = null) {
            var stride = (source.PixelWidth * source.Format.BitsPerPixel + 7) / 8;
            var pixels = new byte[stride * source.PixelHeight];
            source.CopyPixels(pixels, stride, 0);

            var copy = BitmapSource.Create(
                source.PixelWidth, source.PixelHeight, dpi ?? source.DpiX, dpi ?? source.DpiY, source.Format, source.Palette, pixels, stride);
            copy.Freeze();
            return copy;
        }
    }
}
