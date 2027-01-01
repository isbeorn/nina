#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace NINA.Image.ImageAnalysis {

    public class FastGaussianBlur {
        private readonly byte[] gray;
        private readonly ColorPalette palette;

        private readonly int _width;
        private readonly int _height;

        public FastGaussianBlur(Bitmap image) {
            _width = image.Width;
            _height = image.Height;
            palette = image.Palette;
            var rct = new Rectangle(0, 0, _width, _height);
            var bits = image.LockBits(rct, ImageLockMode.ReadOnly, PixelFormat.Format8bppIndexed);
            try {
                int stride = Math.Abs(bits.Stride);
                var source = new byte[_width * _height];
                byte[] row = new byte[stride];

                for (int y = 0; y < _height; y++) {
                    IntPtr rowPtr = IntPtr.Add(bits.Scan0, bits.Stride * y);
                    Marshal.Copy(rowPtr, row, 0, row.Length);
                    Buffer.BlockCopy(row, 0, source, y * _width, _width);
                }

                gray = source;
            } finally {
                image.UnlockBits(bits);
            }
        }

        public Bitmap Process(int radial) {
            var image = new Bitmap(_width, _height, PixelFormat.Format8bppIndexed);
            image.Palette = palette;
            var rct = new Rectangle(0, 0, image.Width, image.Height);
            var bits2 = image.LockBits(rct, ImageLockMode.ReadWrite, PixelFormat.Format8bppIndexed);
            try {
                for (int y = 0; y < _height; y++) {
                    Marshal.Copy(gray, y * _width, IntPtr.Add(bits2.Scan0, bits2.Stride * y), _width);
                }

                BlurInPlace(bits2, radial);
            } finally {
                image.UnlockBits(bits2);
            }
            return image;
        }

        /// <summary>
        /// Same result as <see cref="Process"/> without a copy of the image.
        /// </summary>
        internal static void ApplyInPlace(Bitmap image, int radial) {
            var bits = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.ReadWrite, PixelFormat.Format8bppIndexed);
            try {
                BlurInPlace(bits, radial);
            } finally {
                image.UnlockBits(bits);
            }
        }

        /// <summary>
        /// Runs all box blurs in one pass. A row is only overwritten after every blur has read it.
        /// </summary>
        private static unsafe void BlurInPlace(BitmapData bits, int radial) {
            var blurs = new List<BoxBlur>();
            try {
                foreach (var box in boxesForGauss(radial, 3)) {
                    if (box > 1) {
                        blurs.Add(new BoxBlur(bits, blurs.LastOrDefault(), (box - 1) / 2));
                    }
                }

                for (int y = 0; y < bits.Height && blurs.Count > 0; y++) {
                    byte* row = (byte*)bits.Scan0 + ((long)y * bits.Stride);
                    Unsafe.CopyBlockUnaligned(row, blurs[^1].NextRow(), (uint)bits.Width);
                }
            } finally {
                blurs.ForEach(blur => blur.Dispose());
            }
        }

        private static int[] boxesForGauss(int sigma, int n) {
            var wIdeal = Math.Sqrt((12 * sigma * sigma / n) + 1);
            var wl = (int)Math.Floor(wIdeal);
            if (wl % 2 == 0) wl--;
            var wu = wl + 2;

            var mIdeal = (double)(12 * sigma * sigma - n * wl * wl - 4 * n * wl - 3 * n) / (-4 * wl - 4);
            var m = Math.Round(mIdeal);

            var sizes = new List<int>();
            for (var i = 0; i < n; i++) sizes.Add(i < m ? wl : wu);
            return sizes.ToArray();
        }

        /// <summary>
        /// Box blur that returns its rows from top to bottom and reads the rows of its input only when needed. It averages
        /// horizontally first and then vertically, and rounds down both times. Pixels outside the image repeat the edge.
        /// </summary>
        private sealed unsafe class BoxBlur : IDisposable {
            private const int MaxVectorRadius = 3;

            private readonly BitmapData source;
            private readonly BoxBlur previous;
            private readonly int radius;
            private readonly int width;
            private readonly int height;
            private readonly int bufferedRows;
            private readonly double factor;
            private readonly ushort reciprocal;
            private readonly bool useVectors;

            // Horizontally blurred rows, the column sums over the rows of the current window and the current output row
            private readonly byte* rows;
            private readonly int* sums;
            private readonly byte* output;
            private int nextRow;

            public BoxBlur(BitmapData source, BoxBlur previous, int radius) {
                this.source = source;
                this.previous = previous;
                this.radius = radius;
                width = source.Width;
                height = source.Height;
                bufferedRows = (2 * radius) + 2;
                factor = (double)1 / (radius + radius + 1);
                useVectors = Sse2.IsSupported && radius <= MaxVectorRadius;

                // (sum * reciprocal) >> 16 equals the floating point version for every possible sum up to MaxVectorRadius
                reciprocal = (ushort)((65536 / (radius + radius + 1)) + 1);

                sums = (int*)NativeMemory.Alloc((nuint)width, (nuint)(sizeof(int) + bufferedRows + 1));
                rows = (byte*)(sums + width);
                output = rows + ((long)bufferedRows * width);
            }

            public void Dispose() {
                NativeMemory.Free(sums);
            }

            /// <summary>
            /// The returned row is valid until the next call.
            /// </summary>
            public byte* NextRow() {
                if (nextRow == 0) {
                    FillWindowAboveImage();
                }

                byte* leaving = GetBufferedRow(Math.Max(0, nextRow - radius - 1));
                byte* entering = nextRow + radius < height ? ReadRow(nextRow + radius) : GetBufferedRow(height - 1);
                nextRow++;

                if (useVectors) {
                    MoveWindowVectorized(leaving, entering);
                } else {
                    for (int x = 0; x < width; x++) {
                        sums[x] += entering[x] - leaving[x];
                        output[x] = (byte)Math.Floor(sums[x] * factor);
                    }
                }

                return output;
            }

            private void FillWindowAboveImage() {
                for (int y = 0; y < Math.Min(radius, height); y++) {
                    ReadRow(y);
                }

                for (int x = 0; x < width; x++) {
                    int sum = (radius + 1) * rows[x];
                    for (int y = 0; y < radius; y++) {
                        sum += GetBufferedRow(Math.Min(y, height - 1))[x];
                    }

                    if (useVectors) {
                        ((ushort*)sums)[x] = (ushort)sum;
                    } else {
                        sums[x] = sum;
                    }
                }
            }

            // Vector operations are slow calls until a method is optimized, which would affect the first frames
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            private void MoveWindowVectorized(byte* leaving, byte* entering) {
                var columnSums = (ushort*)sums;
                var multiplier = Vector128.Create(reciprocal);
                int x = 0;

                for (; x <= width - Vector128<byte>.Count; x += Vector128<byte>.Count) {
                    var added = Vector128.Load(entering + x);
                    var removed = Vector128.Load(leaving + x);
                    var low = Vector128.Load(columnSums + x) + Vector128.WidenLower(added) - Vector128.WidenLower(removed);
                    var high = Vector128.Load(columnSums + x + Vector128<ushort>.Count) + Vector128.WidenUpper(added) - Vector128.WidenUpper(removed);

                    low.Store(columnSums + x);
                    high.Store(columnSums + x + Vector128<ushort>.Count);
                    Sse2.PackUnsignedSaturate(Sse2.MultiplyHigh(low, multiplier).AsInt16(), Sse2.MultiplyHigh(high, multiplier).AsInt16()).Store(output + x);
                }

                for (; x < width; x++) {
                    columnSums[x] += (ushort)(entering[x] - leaving[x]);
                    output[x] = (byte)((columnSums[x] * reciprocal) >> 16);
                }
            }

            private byte* GetBufferedRow(int y) {
                return rows + ((long)(y % bufferedRows) * width);
            }

            private byte* ReadRow(int y) {
                byte* input = previous != null ? previous.NextRow() : (byte*)source.Scan0 + ((long)y * source.Stride);
                byte* row = GetBufferedRow(y);

                if (useVectors) {
                    AverageRowVectorized(input, row);
                } else {
                    AverageRow(input, row);
                }

                return row;
            }

            private void AverageRow(byte* input, byte* row) {
                int sum = (radius + 1) * input[0];
                for (int x = 0; x < radius; x++) {
                    sum += input[Math.Min(x, width - 1)];
                }

                for (int x = 0; x < width; x++) {
                    sum += input[Math.Min(x + radius, width - 1)] - input[Math.Max(x - radius - 1, 0)];
                    row[x] = (byte)Math.Floor(sum * factor);
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            private void AverageRowVectorized(byte* input, byte* row) {
                int x = 0;
                for (; x < Math.Min(radius, width); x++) {
                    row[x] = AverageAt(input, x);
                }

                var multiplier = Vector128.Create(reciprocal);
                for (; x <= width - radius - Vector128<ushort>.Count; x += Vector128<ushort>.Count) {
                    var sum = LoadWidened(input + x - 1) + LoadWidened(input + x) + LoadWidened(input + x + 1);
                    for (int i = 2; i <= radius; i++) {
                        sum += LoadWidened(input + x - i) + LoadWidened(input + x + i);
                    }

                    var average = Sse2.MultiplyHigh(sum, multiplier).AsInt16();
                    Unsafe.WriteUnaligned(row + x, Sse2.PackUnsignedSaturate(average, average).AsUInt64().ToScalar());
                }

                for (; x < width; x++) {
                    row[x] = AverageAt(input, x);
                }
            }

            private byte AverageAt(byte* input, int x) {
                int sum = 0;
                for (int i = x - radius; i <= x + radius; i++) {
                    sum += input[Math.Clamp(i, 0, width - 1)];
                }

                return (byte)Math.Floor(sum * factor);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static Vector128<ushort> LoadWidened(byte* pixels) {
                return Vector128.WidenLower(Vector128.CreateScalarUnsafe(Unsafe.ReadUnaligned<ulong>(pixels)).AsByte());
            }
        }
    }
}