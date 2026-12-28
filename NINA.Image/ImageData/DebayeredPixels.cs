#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Enum;
using NINA.Image.ImageAnalysis;
using NINA.Image.Interfaces;
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.Image.ImageData {

    /// <summary>
    /// The color pixels of a debayered image. They are not stored but debayered whenever a result is created from them,
    /// so there is never a full size buffer between the raw image and that result.
    /// They always show the image that was debayered, because they come from a frozen bitmap. Later changes to the raw image data
    /// or to the separated color channels do not affect them.
    /// </summary>
    internal sealed class DebayeredPixels {
        private readonly BitmapSource source;
        private readonly int[,] bayerPattern;
        private readonly Lazy<BitmapSource> bitmap;

        private unsafe delegate void PixelAction(ushort* pixels);

        public DebayeredPixels(BitmapSource source, bool saveColorChannels, bool saveLumChannel, SensorType sensorType) {
            var pattern = ImageUtility.GetBayerPattern(sensorType);

            // Other bitmaps could change or decode their pixels again for each read
            if (source is not CachedBitmap || !source.IsFrozen || source.Format != PixelFormats.Gray16) {
                using var copy = ImageUtility.BitmapFromSource(source);
                source = ImageUtility.ConvertBitmap(copy, PixelFormats.Gray16);
                source.Freeze();
            }

            this.source = source;
            bayerPattern = pattern;
            bitmap = new Lazy<BitmapSource>(() => CreateBitmap(null, null, null));

            if (saveColorChannels || saveLumChannel) {
                // The functions use the local variables, because a stretched image must not keep this object with its unstretched bitmap
                Channels = new LRGBArrays(
                    saveLumChannel ? () => CreateChannels(source, false, true, pattern).Lum : null,
                    saveColorChannels ? () => CreateChannels(source, true, false, pattern) : null);
            }
        }

        /// <summary>
        /// The arrays are created on request, because apart from the luminance only plugins use them
        /// </summary>
        public LRGBArrays Channels { get; }

        /// <summary>
        /// Returns the frozen bitmap. All calls return the same instance.
        /// </summary>
        public BitmapSource GetBitmap() {
            return bitmap.Value;
        }

        /// <summary>
        /// Creates a frozen bitmap with the given maps applied to the pixels. Without maps the pixels stay as they are.
        /// </summary>
        public unsafe BitmapSource CreateBitmap(ushort[] redMap, ushort[] greenMap, ushort[] blueMap) {
            int width = source.PixelWidth;
            int stride = width * 3 * sizeof(ushort);

            return CreateBitmap(pixels => Process((rgb, y) => {
                var target = pixels + (long)y * width * 3;
                if (redMap == null) {
                    Buffer.MemoryCopy(rgb, target, stride, stride);
                } else {
                    ApplyMaps(rgb, target, width, redMap, greenMap, blueMap);
                }
            }));
        }

        /// <summary>
        /// Creates a frozen bitmap with a map for each color channel, which depends on the statistics of that channel.
        /// The values get counted while debayering, so neither the arrays of the channels nor a second pass over them are needed.
        /// </summary>
        public unsafe BitmapSource CreateBitmap(ImageProperties properties, Func<IImageStatistics, ushort[]> createMap) {
            const int valueCount = PixelValueCounter.ValueCount;
            int width = source.PixelWidth;
            int height = source.PixelHeight;
            int stride = width * 3 * sizeof(ushort);
            using var workerCounts = new ThreadLocal<int[]>(() => new int[3 * valueCount], trackAllValues: true);

            return CreateBitmap(pixels => {
                Process((rgb, y) => {
                    PixelValueCounter.AddInterleaved(new ReadOnlySpan<ushort>(rgb, width * 3), workerCounts.Value);
                    Buffer.MemoryCopy(rgb, pixels + (long)y * width * 3, stride, stride);
                });

                ushort[] redMap = CreateMap(0);
                ushort[] greenMap = CreateMap(1);
                ushort[] blueMap = CreateMap(2);
                for (int y = 0; y < height; y++) {
                    var row = pixels + (long)y * width * 3;
                    ApplyMaps(row, row, width, redMap, greenMap, blueMap);
                }
            });

            ushort[] CreateMap(int channel) {
                var counts = new int[valueCount];
                foreach (var worker in workerCounts.Values) {
                    for (int i = 0; i < valueCount; i++) {
                        counts[i] += worker[(channel * valueCount) + i];
                    }
                }

                return createMap(ImageStatistics.Create(properties, counts, width * height));
            }
        }

        private unsafe BitmapSource CreateBitmap(PixelAction fill) {
            int width = source.PixelWidth;
            int height = source.PixelHeight;
            int stride = width * 3 * sizeof(ushort);
            int size = checked(stride * height);

            var pixels = (ushort*)NativeMemory.Alloc((nuint)size);
            try {
                fill(pixels);

                var created = BitmapSource.Create(width, height, 96, 96, PixelFormats.Rgb48, null, (IntPtr)pixels, size, stride);
                created.Freeze();
                return created;
            } finally {
                NativeMemory.Free(pixels);
            }
        }

        private static LRGBArrays CreateChannels(
            BitmapSource source,
            bool saveColorChannels,
            bool saveLumChannel,
            int[,] bayerPattern,
            BayerFilter16bpp.RowAction processRow = null) {
            var filter = new BayerFilter16bpp {
                BayerPattern = bayerPattern,
                SaveColorChannels = saveColorChannels,
                SaveLumChannel = saveLumChannel
            };
            filter.Process(source, processRow);
            return filter.LRGBArrays;
        }

        /// <summary>
        /// Debayers the image and creates the luminance on the way if it is still missing
        /// </summary>
        private void Process(BayerFilter16bpp.RowAction processRow) {
            bool createLum = Channels is { IsLumCreated: false };
            var created = CreateChannels(source, false, createLum, bayerPattern, processRow);

            if (createLum) {
                Channels.SetLumIfMissing(created.Lum);
            }
        }

        private static unsafe void ApplyMaps(ushort* rgb, ushort* target, int width, ushort[] redMap, ushort[] greenMap, ushort[] blueMap) {
            fixed (ushort* red = redMap)
            fixed (ushort* green = greenMap)
            fixed (ushort* blue = blueMap) {
                for (int i = 0; i < width * 3; i += 3) {
                    target[i] = red[rgb[i]];
                    target[i + 1] = green[rgb[i + 1]];
                    target[i + 2] = blue[rgb[i + 2]];
                }
            }
        }
    }
}
