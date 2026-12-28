#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace NINA.Image.ImageAnalysis {

    /// <summary>
    /// 3x3 median for 8 bit grayscale images with the same output, byte for byte, as <see cref="Accord.Imaging.Filters.Median"/>.
    /// </summary>
    internal static unsafe class MedianKernel {
        private const int BlockSize = 16;

        public static void ApplyInPlace(Bitmap image) {
            BitmapData data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.ReadWrite, PixelFormat.Format8bppIndexed);
            try {
                ApplyInPlace((byte*)data.Scan0, data.Stride, data.Width, data.Height);
            } finally {
                image.UnlockBits(data);
            }
        }

        public static void ApplyInPlace(byte* image, int stride, int width, int height) {
            // Copies of the current row and the one above, because their pixels are replaced while they are still needed
            byte* copies = (byte*)NativeMemory.Alloc(2 * (nuint)width);

            try {
                for (int y = 0; y < height; y++) {
                    byte* row = image + ((long)y * stride);
                    byte* current = copies + (y % 2 * width);
                    byte* above = copies + ((y + 1) % 2 * width);
                    new ReadOnlySpan<byte>(row, width).CopyTo(new Span<byte>(current, width));
                    FilterRow(y > 0 ? above : null, current, y < height - 1 ? row + stride : null, row, width);
                }
            } finally {
                NativeMemory.Free(copies);
            }
        }

        private static void FilterRow(byte* above, byte* row, byte* below, byte* target, int width) {
            if (above != null && below != null && width >= BlockSize + 2) {
                target[0] = GetMedian(above, row, below, 0, width);
                FilterInnerPixels(above, row, below, target, width);
                target[width - 1] = GetMedian(above, row, below, width - 1, width);
            } else {
                for (int x = 0; x < width; x++) {
                    target[x] = GetMedian(above, row, below, x, width);
                }
            }
        }

        /// <summary>
        /// The median of nine pixels is the median of the highest minimum, the median of the medians and the lowest maximum of the three columns.
        /// </summary>
        // Vector operations are slow calls until a method is optimized, which would affect the first frames
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void FilterInnerPixels(byte* above, byte* row, byte* below, byte* target, int width) {
            int last = width - 1 - BlockSize;

            for (int x = 1; ; x = Math.Min(x + BlockSize, last)) {
                SortColumns(above + x - 1, row + x - 1, below + x - 1, out Vector128<byte> low0, out Vector128<byte> middle0, out Vector128<byte> high0);
                SortColumns(above + x, row + x, below + x, out Vector128<byte> low1, out Vector128<byte> middle1, out Vector128<byte> high1);
                SortColumns(above + x + 1, row + x + 1, below + x + 1, out Vector128<byte> low2, out Vector128<byte> middle2, out Vector128<byte> high2);

                Vector128<byte> highestLow = Vector128.Max(Vector128.Max(low0, low1), low2);
                Vector128<byte> lowestHigh = Vector128.Min(Vector128.Min(high0, high1), high2);
                GetMedian(highestLow, GetMedian(middle0, middle1, middle2), lowestHigh).Store(target + x);

                // The last block overlaps the one before
                if (x == last) {
                    break;
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void SortColumns(byte* above, byte* row, byte* below, out Vector128<byte> low, out Vector128<byte> middle, out Vector128<byte> high) {
            Vector128<byte> a = Vector128.Load(above);
            Vector128<byte> b = Vector128.Load(row);
            Vector128<byte> c = Vector128.Load(below);
            Vector128<byte> lower = Vector128.Min(a, b);
            Vector128<byte> upper = Vector128.Max(a, b);

            low = Vector128.Min(lower, c);
            high = Vector128.Max(upper, c);
            middle = Vector128.Max(lower, Vector128.Min(upper, c));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<byte> GetMedian(Vector128<byte> a, Vector128<byte> b, Vector128<byte> c) {
            return Vector128.Max(Vector128.Min(a, b), Vector128.Min(Vector128.Max(a, b), c));
        }

        /// <summary>
        /// Median of the pixels inside of the image. It is the higher one of the two in the middle if their count is even.
        /// </summary>
        private static byte GetMedian(byte* above, byte* row, byte* below, int x, int width) {
            Span<byte> values = stackalloc byte[9];
            int count = 0;

            for (int i = Math.Max(0, x - 1); i <= Math.Min(width - 1, x + 1); i++) {
                if (above != null) {
                    values[count++] = above[i];
                }

                values[count++] = row[i];

                if (below != null) {
                    values[count++] = below[i];
                }
            }

            values[..count].Sort();
            return values[count >> 1];
        }
    }
}