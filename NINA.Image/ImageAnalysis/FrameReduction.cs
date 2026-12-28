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
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.Image.ImageAnalysis {

    /// <summary>
    /// Scales 16 bit frames down to thumbnails while it reads them in strips, without another copy of the full frame.
    /// Every pixel is the mean of a block of whole source pixels.
    /// </summary>
    internal static unsafe class FrameReduction {

        // The blocks differ by up to one row and column. In smaller blocks that would be visible.
        private const int MinBlockSize = 8;

        public static bool CanReduce(BitmapSource image, int width, int height) {
            return DisplayBitmap.NeedsCopy(image)
                && (image.Format == PixelFormats.Gray16 || image.Format == PixelFormats.Rgb48)
                && width > 0
                && height > 0
                && image.PixelWidth / width >= MinBlockSize
                && image.PixelHeight / height >= MinBlockSize;
        }

        /// <summary>
        /// Returns a frozen Pbgra32 bitmap with 96 DPI.
        /// </summary>
        public static BitmapSource Create(BitmapSource image, int width, int height) {
            var channels = image.Format == PixelFormats.Rgb48 ? 3 : 1;
            var sourceWidth = image.PixelWidth;
            var sourceHeight = image.PixelHeight;
            var stride = width * 4;
            var pixels = new byte[stride * height];
            var samples = sourceWidth * channels;

            // A pooled array of this size could keep the memory of released raw data in use, see ScratchMemory
            var sums = (uint*)NativeMemory.Alloc((nuint)samples, sizeof(uint));

            try {
                var columnSums = new Span<uint>(sums, samples);
                using var reader = new GrayConversion.RowReader(image);

                for (var y = 0; y < height; y++) {
                    var firstRow = GetBlockStart(y, sourceHeight, height);
                    var endRow = GetBlockStart(y + 1, sourceHeight, height);

                    columnSums.Clear();
                    for (var row = firstRow; row < endRow; row++) {
                        AddRow(reader.GetRow(row), columnSums);
                    }

                    WriteMeans(columnSums, sourceWidth, channels, endRow - firstRow, pixels.AsSpan(y * stride, stride));
                }
            } finally {
                NativeMemory.Free(sums);
            }

            var reduced = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
            reduced.Freeze();
            return reduced;
        }

        private static int GetBlockStart(int block, int sourceLength, int blocks) {
            return (int)((long)block * sourceLength / blocks);
        }

        // Without the attribute the first frames would run slow, unoptimized vector code
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void AddRow(ReadOnlySpan<ushort> row, Span<uint> columnSums) {
            var x = 0;

            fixed (ushort* from = row)
            fixed (uint* to = columnSums) {
                for (; x <= row.Length - Vector<ushort>.Count; x += Vector<ushort>.Count) {
                    Vector.Widen(Vector.Load(from + x), out var low, out var high);
                    (Vector.Load(to + x) + low).Store(to + x);
                    (Vector.Load(to + x + Vector<uint>.Count) + high).Store(to + x + Vector<uint>.Count);
                }

                for (; x < row.Length; x++) {
                    to[x] += from[x];
                }
            }
        }

        private static void WriteMeans(ReadOnlySpan<uint> columnSums, int sourceWidth, int channels, int rows, Span<byte> target) {
            var width = target.Length / 4;

            for (var x = 0; x < width; x++) {
                var firstColumn = GetBlockStart(x, sourceWidth, width);
                var endColumn = GetBlockStart(x + 1, sourceWidth, width);
                var count = (ulong)(endColumn - firstColumn) * (ulong)rows;
                var pixel = target.Slice(x * 4, 4);

                // The same levels as in the display copy: gray is divided by 257 and rounded, color keeps the upper byte.
                if (channels == 1) {
                    var gray = (byte)((SumBlock(columnSums, firstColumn, endColumn, 1, 0) + count * 128) / (count * 257));
                    pixel[0] = pixel[1] = pixel[2] = gray;
                } else {
                    for (var channel = 0; channel < 3; channel++) {
                        pixel[2 - channel] = (byte)(SumBlock(columnSums, firstColumn, endColumn, 3, channel) / (count * 256));
                    }
                }

                pixel[3] = byte.MaxValue;
            }
        }

        private static ulong SumBlock(ReadOnlySpan<uint> columnSums, int firstColumn, int endColumn, int channels, int channel) {
            var sum = 0UL;
            for (var column = firstColumn; column < endColumn; column++) {
                sum += columnSums[column * channels + channel];
            }

            return sum;
        }
    }
}
