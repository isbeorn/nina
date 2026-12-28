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
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace NINA.Image.ImageAnalysis {

    /// <summary>
    /// Row by row version of <c>new Accord.Imaging.Filters.GaussianBlur(1.4, 5)</c> for 8 bit grayscale with identical output.
    /// </summary>
    internal static unsafe class GaussianBlur5x5 {

        /// <summary>
        /// Number of rows, each as wide as the image, that the buffer for the row sums has to hold.
        /// </summary>
        public const int RowCount = 5;

        private const int Radius = 2;

        // (sum * Reciprocal) >> 22 equals sum / 71, the sum of the kernel, for every possible sum from 0 to 255 * 71
        private const ushort Reciprocal = 59075;

        /// <summary>
        /// 1 2 2 2 1
        /// 2 4 5 4 2
        /// 2 5 7 5 2
        /// 2 4 5 4 2
        /// 1 2 2 2 1
        /// </summary>
        private static ReadOnlySpan<byte> Kernel => [1, 2, 2, 2, 1, 2, 4, 5, 4, 2, 2, 5, 7, 5, 2, 2, 4, 5, 4, 2, 1, 2, 2, 2, 1];

        /// <summary>
        /// Blurs row y. Rows have to be requested in ascending order because the sums of previous rows are reused.
        /// </summary>
        public static void BlurRow(byte* source, int stride, int width, int height, int y, ushort* rowSums, byte* destination) {
            if (!Sse2.IsSupported || width < (2 * Radius) + Vector128<ushort>.Count || y < Radius || y >= height - Radius) {
                for (int x = 0; x < width; x++) {
                    destination[x] = BlurPixel(source, stride, width, height, x, y);
                }

                return;
            }

            for (int i = y == Radius ? 0 : y + Radius; i <= y + Radius; i++) {
                SumRow(source + ((long)i * stride), width, rowSums + ((i % RowCount) * width));
            }

            for (int x = 0; x < Radius; x++) {
                destination[x] = BlurPixel(source, stride, width, height, x, y);
                destination[width - 1 - x] = BlurPixel(source, stride, width, height, width - 1 - x, y);
            }

            BlurInnerPixels(source + ((long)y * stride), stride, width, y, rowSums, destination);
        }

        /// <summary>
        /// The kernel is the product of the vector 1 2 2 2 1 with itself, plus 1 for the four direct neighbors and 3 for the center.
        /// The last vector of a row overlaps the previous one.
        /// </summary>
        // Vector operations are slow calls until a method is optimized, which would affect the first frames
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void BlurInnerPixels(byte* row, int stride, int width, int y, ushort* rowSums, byte* destination) {
            ushort* sums0 = rowSums + (((y - 2) % RowCount) * width);
            ushort* sums1 = rowSums + (((y - 1) % RowCount) * width);
            ushort* sums2 = rowSums + ((y % RowCount) * width);
            ushort* sums3 = rowSums + (((y + 1) % RowCount) * width);
            ushort* sums4 = rowSums + (((y + 2) % RowCount) * width);
            int last = width - Radius - Vector128<ushort>.Count;
            Vector128<ushort> reciprocal = Vector128.Create(Reciprocal);

            for (int i = Radius; i < width - Radius; i += Vector128<ushort>.Count) {
                int x = Math.Min(i, last);
                byte* p = row + x;
                Vector128<ushort> inner = Vector128.Load(sums1 + x) + Vector128.Load(sums2 + x) + Vector128.Load(sums3 + x);
                Vector128<ushort> center = LoadWidened(p);
                Vector128<ushort> sum = Vector128.Load(sums0 + x) + Vector128.Load(sums4 + x) + inner + inner
                    + LoadWidened(p - stride) + LoadWidened(p + stride) + LoadWidened(p - 1) + LoadWidened(p + 1)
                    + center + center + center;
                Vector128<short> blurred = (Sse2.MultiplyHigh(sum, reciprocal) >>> 6).AsInt16();

                Unsafe.WriteUnaligned(destination + x, Sse2.PackUnsignedSaturate(blurred, blurred).AsUInt64().ToScalar());
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void SumRow(byte* row, int width, ushort* sums) {
            int last = width - Radius - Vector128<ushort>.Count;

            for (int i = Radius; i < width - Radius; i += Vector128<ushort>.Count) {
                int x = Math.Min(i, last);
                byte* p = row + x;
                Vector128<ushort> inner = LoadWidened(p - 1) + LoadWidened(p) + LoadWidened(p + 1);
                Vector128.Store(LoadWidened(p - 2) + LoadWidened(p + 2) + inner + inner, sums + x);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<ushort> LoadWidened(byte* pixels) {
            return Vector128.WidenLower(Vector128.CreateScalarUnsafe(Unsafe.ReadUnaligned<ulong>(pixels)).AsByte());
        }

        /// <summary>
        /// Applies the kernel to one pixel. Close to the edge only the part of the kernel inside the image counts.
        /// </summary>
        private static byte BlurPixel(byte* source, int stride, int width, int height, int x, int y) {
            int sum = 0;
            int divisor = 0;

            for (int i = Math.Max(0, y - Radius); i <= Math.Min(height - 1, y + Radius); i++) {
                for (int j = Math.Max(0, x - Radius); j <= Math.Min(width - 1, x + Radius); j++) {
                    int weight = Kernel[((i - y + Radius) * 5) + j - x + Radius];
                    sum += weight * source[((long)i * stride) + j];
                    divisor += weight;
                }
            }

            return (byte)(sum / divisor);
        }
    }
}