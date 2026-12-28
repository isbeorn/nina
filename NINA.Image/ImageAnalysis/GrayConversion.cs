#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Utility;
using System;
using System.Buffers;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using CachedBitmap = System.Windows.Media.Imaging.CachedBitmap;
using PixelFormats = System.Windows.Media.PixelFormats;

namespace NINA.Image.ImageAnalysis {

    /// <summary>
    /// Converts rendered images to 8 bit gray. The pixels are read in strips that fit into the cache instead of through full frame copies.
    /// </summary>
    internal static class GrayConversion {
        private const int StripBytes = 128 * 1024;

        // The weights that Accord's Grayscale filter applies to Rgb48, whose first channel is red, in units of 1/10000
        private const int RedWeight = 721;
        private const int GreenWeight = 7154;
        private const int BlueWeight = 2125;
        private const int WeightSum = RedWeight + GreenWeight + BlueWeight;

        /// <summary>
        /// Converts a source to an 8 bit gray bitmap. Gray16 keeps the upper byte of each pixel, any other format is reduced to its luminance.
        /// </summary>
        public static Bitmap ToGray8(BitmapSource source) {
            using (MyStopWatch.Measure()) {
                return Convert(ToGray16OrRgb48(source), Accord.Imaging.Image.CreateGrayscaleImage(source.PixelWidth, source.PixelHeight));
            }
        }

        /// <summary>
        /// Converts a source like <see cref="ToGray8"/>, but to a 24 bit bitmap with the gray value in all three channels.
        /// </summary>
        public static Bitmap ToGray24(BitmapSource source) {
            using (MyStopWatch.Measure()) {
                return Convert(ToGray16OrRgb48(source), new Bitmap(source.PixelWidth, source.PixelHeight, PixelFormat.Format24bppRgb));
            }
        }

        private static BitmapSource ToGray16OrRgb48(BitmapSource source) {
            return source.Format == PixelFormats.Gray16 || source.Format == PixelFormats.Rgb48 ? source : new FormatConvertedBitmap(source, PixelFormats.Rgb48, null, 0);
        }

        private static Bitmap Convert(BitmapSource source, Bitmap target) {
            try {
                BitmapData targetData = target.LockBits(new Rectangle(0, 0, target.Width, target.Height), ImageLockMode.WriteOnly, target.PixelFormat);
                try {
                    ConvertRows(source, targetData);
                } finally {
                    target.UnlockBits(targetData);
                }

                return target;
            } catch {
                target.Dispose();
                throw;
            }
        }

        private static unsafe void ConvertRows(BitmapSource source, BitmapData target) {
            using var reader = new RowReader(source);
            byte[] grayRow = ArrayPool<byte>.Shared.Rent(target.Width);
            try {
                fixed (byte* gray = grayRow) {
                    for (int y = 0; y < target.Height; y++) {
                        byte* targetRow = (byte*)target.Scan0 + (long)y * target.Stride;

                        if (target.PixelFormat == PixelFormat.Format24bppRgb) {
                            reader.ReadRow(y, gray);
                            ExpandGray8Row(gray, targetRow, target.Width);
                        } else {
                            reader.ReadRow(y, targetRow);
                        }
                    }
                }
            } finally {
                ArrayPool<byte>.Shared.Return(grayRow);
            }
        }

        /// <summary>
        /// Reads single rows of a Gray16 or Rgb48 source, as they are or as 8 bit gray. The rows have to be read in ascending order.
        /// </summary>
        internal sealed unsafe class RowReader : IDisposable {
            private readonly BitmapSource source;
            private readonly bool isColor;
            private readonly int width;
            private readonly int height;
            private readonly int samplesPerRow;
            private readonly int stripRows;
            private readonly ushort* strip;
            private int stripStart;
            private int stripEnd;

            public RowReader(BitmapSource source) {
                this.source = IsInMemory(source) ? source : new CachedBitmap(source, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                isColor = source.Format == PixelFormats.Rgb48;
                width = source.PixelWidth;
                height = source.PixelHeight;
                samplesPerRow = isColor ? width * 3 : width;
                stripRows = Math.Clamp(StripBytes / (samplesPerRow * sizeof(ushort)), 1, height);

                // A pooled array of this size could keep the memory of released raw data in use, see ScratchMemory
                strip = (ushort*)NativeMemory.Alloc((nuint)stripRows * (nuint)samplesPerRow, sizeof(ushort));
            }

            /// <summary>
            /// The samples stay valid until the next row is read
            /// </summary>
            public ReadOnlySpan<ushort> GetRow(int y) {
                if (y >= stripEnd) {
                    int rows = Math.Min(stripRows, height - y);
                    int stride = samplesPerRow * sizeof(ushort);
                    source.CopyPixels(new Int32Rect(0, y, width, rows), (IntPtr)strip, rows * stride, stride);
                    stripStart = y;
                    stripEnd = y + rows;
                }

                return new ReadOnlySpan<ushort>(strip + ((y - stripStart) * samplesPerRow), samplesPerRow);
            }

            public void ReadRow(int y, byte* target) {
                fixed (ushort* row = GetRow(y)) {
                    if (isColor) {
                        ConvertRgb48Row(row, target, width);
                    } else {
                        ConvertGray16Row(row, target, width);
                    }
                }
            }

            public void Dispose() {
                NativeMemory.Free(strip);
            }

            /// <summary>
            /// Other sources decode or compute their pixels on demand and could repeat that work for every strip.
            /// </summary>
            private static bool IsInMemory(BitmapSource source) {
                return source is CachedBitmap or InteropBitmap or WriteableBitmap
                    || source is CroppedBitmap cropped && IsInMemory(cropped.Source);
            }
        }

        /// <summary>
        /// Computes the upper byte of the luminance that <see cref="ConvertRgb48Pixel"/> defines.
        /// The vector path divides the exact integer sum. Rounding of the floating point sum only matters where that sum is a multiple of 256, so these pixels are recomputed.
        /// </summary>
        // Vector code is not precompiled. Without this attribute it starts unoptimized, which slows down the first frames, most of all on a PC with few cores
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        internal static unsafe void ConvertRgb48Row(ushort* source, byte* target, int width) {
            int x = 0;

            if (Ssse3.IsSupported) {
                // The last load ends two samples behind the eighth pixel
                for (; x <= width - 9; x += 8, source += 24) {
                    Vector128<int> low = DivideLuminance(source, out Vector128<int> lowIsMultiple);
                    Vector128<int> high = DivideLuminance(source + 12, out Vector128<int> highIsMultiple);
                    Vector128<short> gray = Sse2.PackSignedSaturate(low, high);
                    Sse2.StoreScalar((long*)(target + x), Sse2.PackUnsignedSaturate(gray, gray).AsInt64());

                    if ((lowIsMultiple | highIsMultiple) != Vector128<int>.Zero) {
                        for (int i = 0; i < 8; i++) {
                            target[x + i] = ConvertRgb48Pixel(source + i * 3);
                        }
                    }
                }
            }

            for (; x < width; x++, source += 3) {
                target[x] = ConvertRgb48Pixel(source);
            }
        }

        private static unsafe byte ConvertRgb48Pixel(ushort* pixel) {
            return (byte)((ushort)(0.2125 * pixel[2] + 0.7154 * pixel[1] + 0.0721 * pixel[0]) >> 8);
        }

        /// <summary>
        /// Divides the weighted sums of four pixels by 256 * 10000, which is 4096 * 625.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static unsafe Vector128<int> DivideLuminance(ushort* pixels, out Vector128<int> isMultiple) {
            // MultiplyAddAdjacent expects signed samples. The shift by 32768 is reverted in the sum
            Vector128<ushort> signFlip = Vector128.Create((ushort)0x8000);
            Vector128<byte> redGreenThenBlue = Vector128.Create((byte)0, 1, 2, 3, 6, 7, 8, 9, 4, 5, 0x80, 0x80, 10, 11, 0x80, 0x80);
            Vector128<long> first = Ssse3.Shuffle((Vector128.Load(pixels) ^ signFlip).AsByte(), redGreenThenBlue).AsInt64();
            Vector128<long> second = Ssse3.Shuffle((Vector128.Load(pixels + 6) ^ signFlip).AsByte(), redGreenThenBlue).AsInt64();

            Vector128<int> sum = Vector128.Create(0x8000 * WeightSum)
                + Sse2.MultiplyAddAdjacent(Sse2.UnpackLow(first, second).AsInt16(), Vector128.Create(GreenWeight << 16 | RedWeight).AsInt16())
                + Sse2.MultiplyAddAdjacent(Sse2.UnpackHigh(first, second).AsInt16(), Vector128.Create(BlueWeight).AsInt16());

            // The factor is the next float above 1 / 625, so the truncated product equals the integer quotient for all possible sums.
            // 0.0016f lies below 1 / 625 and would only work because the product is rounded up at multiples of 625
            Vector128<int> shifted = sum >>> 12;
            Vector128<int> quotient = Sse2.ConvertToVector128Int32WithTruncation(Sse2.ConvertToVector128Single(shifted) * 0.0016000001f);
            Vector128<int> remainder = sum & Vector128.Create(0xFFF) | shifted - Sse2.MultiplyAddAdjacent(quotient.AsInt16(), Vector128.Create(625).AsInt16());

            isMultiple = Vector128.Equals(remainder, Vector128<int>.Zero);
            return quotient;
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static unsafe void ConvertGray16Row(ushort* source, byte* target, int width) {
            int x = 0;

            for (; x <= width - Vector128<byte>.Count; x += Vector128<byte>.Count) {
                Vector128<ushort> low = Vector128.Load(source + x) >>> 8;
                Vector128<ushort> high = Vector128.Load(source + x + Vector128<ushort>.Count) >>> 8;
                Vector128.Narrow(low, high).Store(target + x);
            }

            for (; x < width; x++) {
                target[x] = (byte)(source[x] >> 8);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static unsafe void ExpandGray8Row(byte* source, byte* target, int width) {
            int x = 0;

            for (; x <= width - Vector128<byte>.Count; x += Vector128<byte>.Count, target += 48) {
                Vector128<byte> gray = Vector128.Load(source + x);
                Vector128.Shuffle(gray, Vector128.Create((byte)0, 0, 0, 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5)).Store(target);
                Vector128.Shuffle(gray, Vector128.Create((byte)5, 5, 6, 6, 6, 7, 7, 7, 8, 8, 8, 9, 9, 9, 10, 10)).Store(target + 16);
                Vector128.Shuffle(gray, Vector128.Create((byte)10, 11, 11, 11, 12, 12, 12, 13, 13, 13, 14, 14, 14, 15, 15, 15)).Store(target + 32);
            }

            for (; x < width; x++, target += 3) {
                target[0] = target[1] = target[2] = source[x];
            }
        }
    }
}
