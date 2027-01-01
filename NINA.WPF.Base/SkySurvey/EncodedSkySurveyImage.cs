#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.WPF.Base.SkySurvey {

    /// <summary>
    /// The JPEG files of an offline cache entry in memory. A frozen image can be encoded on a worker thread.
    /// No file exists until <see cref="CacheSkySurvey"/> adds the complete entry.
    /// </summary>
    internal sealed class EncodedSkySurveyImage {
        private static readonly int[] thumbnailSizes = [CacheImage.BigThumbnailSize, CacheImage.MediumThumbnailSize, CacheImage.SmallThumbnailSize];

        private readonly byte[] image;
        private readonly byte[][] thumbnails;

        private EncodedSkySurveyImage(byte[] image, byte[][] thumbnails) {
            this.image = image;
            this.thumbnails = thumbnails;
        }

        public static EncodedSkySurveyImage Create(BitmapSource image) {
            return new EncodedSkySurveyImage(Encode(image), thumbnailSizes.Select(size => Encode(Scale(image, size))).ToArray());
        }

        public void Save(string path) {
            File.WriteAllBytes(path, image);
            for (int i = 0; i < thumbnails.Length; i++) {
                File.WriteAllBytes(CacheImage.GetImagePathForThumbnail(path, thumbnailSizes[i]), thumbnails[i]);
            }
        }

        private static BitmapSource Scale(BitmapSource image, int size) {
            return new TransformedBitmap(image, new ScaleTransform((double)size / image.PixelWidth, (double)size / image.PixelHeight));
        }

        private static byte[] Encode(BitmapSource image) {
            using var stream = new MemoryStream();
            var encoder = new JpegBitmapEncoder { QualityLevel = 70 };
            encoder.Frames.Add(BitmapFrame.Create(image));
            encoder.Save(stream);
            return stream.ToArray();
        }
    }
}
