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
using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Windows.Media.Imaging;
using PixelFormats = System.Windows.Media.PixelFormats;

namespace NINA.Image.ImageAnalysis {

    /// <summary>
    /// Reduces images with the same output, byte for byte, as <see cref="Accord.Imaging.Filters.ResizeBicubic"/> for 8 bit grayscale.
    /// That filter sums up 16 weighted pixels in floating point and cuts off the fraction. Here 16 bit integers give a close result
    /// together with a limit for its error. Only results that are closer to an integer than this limit need the original sum.
    /// </summary>
    internal static unsafe class ResizeKernel {
        private const int Taps = 4;
        private const int BlockSize = 8;

        // Fraction bits of the weights, of a blended row and of the product of both
        private const int WeightBits = 15;
        private const int BlendBits = 7;
        private const int SumBits = WeightBits + BlendBits;

        // The mean of the 8 bit range is subtracted from blended rows, so that they fit into 16 bits
        private const int Mean = 128;

        // Largest sum of the absolute values of four weights and largest absolute value in a blended row
        private const double MaxWeightSum = 1.25;
        private const double MaxBlended = (Mean * MaxWeightSum) + 1;

        // Fraction bits of the product of two weights for half the size, which are -1/16 and 9/16
        private const int HalfSumBits = 8;

        public static bool IsSupported(BitmapSource source) {
            return Sse2.IsSupported && (source.Format == PixelFormats.Gray16 || source.Format == PixelFormats.Rgb48);
        }

        /// <summary>
        /// Same result as <see cref="GrayConversion.ToGray8"/> followed by <see cref="DetectionUtility.ResizeForDetection"/>, but without the
        /// full size 8 bit image in between. The factor must not be larger than 1.
        /// </summary>
        public static Bitmap ReduceToGray8(BitmapSource source, double resizeFactor) {
            using (MyStopWatch.Measure()) {
                using var reader = new GrayConversion.RowReader(source);
                int newWidth = (int)Math.Floor(source.PixelWidth * resizeFactor);
                int newHeight = (int)Math.Floor(source.PixelHeight * resizeFactor);
                Bitmap target = Accord.Imaging.Image.CreateGrayscaleImage(newWidth, newHeight);

                try {
                    BitmapData data = target.LockBits(new Rectangle(0, 0, newWidth, newHeight), ImageLockMode.WriteOnly, target.PixelFormat);
                    try {
                        Reduce(reader, source.PixelWidth, source.PixelHeight, (byte*)data.Scan0, data.Stride, newWidth, newHeight);
                    } finally {
                        target.UnlockBits(data);
                    }

                    return target;
                } catch {
                    target.Dispose();
                    throw;
                }
            }
        }

        private static void Reduce(GrayConversion.RowReader reader, int width, int height, byte* target, int targetStride, int newWidth, int newHeight) {
            // Additional columns up to a full block repeat column 0. Pixel rows have one more pixel on the left and two on the right
            int columns = (newWidth + BlockSize - 1) / BlockSize * BlockSize;
            int rowSize = (width + 3 + 63) / 64 * 64;
            byte* memory = (byte*)NativeMemory.AlignedAlloc(((nuint)rowSize * (Taps + sizeof(short))) + ((nuint)columns * 46), 64);

            try {
                byte* pixels = memory;
                short* blended = (short*)(pixels + (Taps * rowSize));
                double* weights = (double*)(blended + rowSize);
                short* scaledWeights = (short*)(weights + (Taps * columns));
                int* starts = (int*)(scaledWeights + (Taps * columns));
                byte* result = (byte*)(starts + columns);
                byte* uncertain = result + columns;

                double columnError = 0;
                for (int x = 0; x < columns; x++) {
                    starts[x] = GetWeights(x < newWidth ? x : 0, (double)width / newWidth, weights + (Taps * x), scaledWeights + (Taps * x), out double error);
                    columnError = Math.Max(columnError, error);
                }

                bool isHalf = width == 2 * newWidth && height == 2 * newHeight;
                double* rowWeights = stackalloc double[Taps];
                short* scaledRowWeights = stackalloc short[Taps];
                byte** rows = stackalloc byte*[Taps];
                int nextRow = 0;

                for (int y = 0; y < newHeight; y++) {
                    int start = GetWeights(y, (double)height / newHeight, rowWeights, scaledRowWeights, out double rowError);

                    for (int i = 0; i < Taps; i++) {
                        int row = Math.Clamp(start + i - 1, 0, height - 1);
                        rows[i] = pixels + (row % Taps * rowSize);

                        if (row >= nextRow) {
                            reader.ReadRow(row, rows[i] + 1);
                            rows[i][0] = rows[i][1];
                            rows[i][width + 1] = rows[i][width + 2] = rows[i][width];
                            nextRow = row + 1;
                        }
                    }

                    if (isHalf && y > 0) {
                        HalveRow(rows, blended, width + 3, result, columns);
                        result[0] = SumWeightedPixels(rows, starts[0], rowWeights, weights);
                        new ReadOnlySpan<byte>(result, newWidth).CopyTo(new Span<byte>(target + ((long)y * targetStride), newWidth));
                        continue;
                    }

                    // Nothing is rounded if the size is divided by 1.5, 2, 3 or 4 without remainder
                    int lostBits = ((ushort)scaledRowWeights[0] | (ushort)scaledRowWeights[1] | (ushort)scaledRowWeights[2] | (ushort)scaledRowWeights[3]) & ((1 << (WeightBits - BlendBits)) - 1);
                    double blendError = (Mean * rowError) + (rowError > 0 || lostBits != 0 ? 0.5 / (1 << BlendBits) : 0);
                    double maxError = (MaxWeightSum * blendError) + (MaxBlended * columnError);
                    int tolerance = maxError > 0 ? (int)(maxError * (1 << SumBits)) + 2 : 0;
                    double mean = Mean * (rowWeights[0] + rowWeights[1] + rowWeights[2] + rowWeights[3]);

                    BlendRows(rows, scaledRowWeights, blended, width + 3);
                    ResampleRow(blended, starts, scaledWeights, columns, (int)Math.Round(mean * (1 << SumBits)), tolerance, result, uncertain);

                    // The weights of column 0 do not add up to 1, which the correction of the mean relies on
                    uncertain[0] |= 1;

                    for (int block = 0; block < columns / BlockSize; block++) {
                        for (int mask = uncertain[block]; mask != 0; mask &= mask - 1) {
                            int x = (block * BlockSize) + BitOperations.TrailingZeroCount(mask);
                            result[x] = SumWeightedPixels(rows, starts[x], rowWeights, weights + (Taps * x));
                        }
                    }

                    new ReadOnlySpan<byte>(result, newWidth).CopyTo(new Span<byte>(target + ((long)y * targetStride), newWidth));
                }
            } finally {
                NativeMemory.AlignedFree(memory);
            }
        }

        /// <summary>
        /// Returns the last pixel before the center of a new pixel along with the weights of the four pixels around it.
        /// The scaled weights are negative, because 1 does not fit into 16 bits otherwise. Two scaled weights cancel out the sign.
        /// </summary>
        private static int GetWeights(int position, double factor, double* weights, short* scaledWeights, out double error) {
            double center = (position * factor) - 0.5;
            int start = (int)center;
            double offset = center - start;
            error = 0;

            for (int i = 0; i < Taps; i++) {
                weights[i] = GetWeight(i - 1 - offset);

                double scaled = weights[i] * -(1 << WeightBits);
                scaledWeights[i] = (short)Math.Round(scaled);
                error += Math.Abs(scaled - scaledWeights[i]) / (1 << WeightBits);
            }

            return start;
        }

        /// <summary>
        /// Bicubic kernel with the coefficient -0.5
        /// </summary>
        private static double GetWeight(double distance) {
            double x = Math.Abs(distance);

            if (x <= 1) {
                return (((1.5 * x) - 2.5) * x * x) + 1;
            }

            return x < 2 ? (((((-0.5 * x) + 2.5) * x) - 4) * x) + 2 : 0;
        }

        /// <summary>
        /// Adds up four weighted rows. The rounded result is negated and reduced by the mean.
        /// </summary>
        // Vector operations are slow calls until a method is optimized, which would affect the first frames
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void BlendRows(byte** rows, short* weights, short* blended, int width) {
            Vector128<short> weights01 = Vector128.Create(*(int*)weights).AsInt16();
            Vector128<short> weights23 = Vector128.Create(*(int*)(weights + 2)).AsInt16();
            Vector128<int> offset = Vector128.Create((1 << (WeightBits - BlendBits - 1)) - (Mean * (weights[0] + weights[1] + weights[2] + weights[3])));
            byte* row0 = rows[0], row1 = rows[1], row2 = rows[2], row3 = rows[3];

            for (int x = 0; x < width; x += BlockSize) {
                Vector128<byte> pixels01 = Sse2.UnpackLow(LoadBlock(row0 + x), LoadBlock(row1 + x));
                Vector128<byte> pixels23 = Sse2.UnpackLow(LoadBlock(row2 + x), LoadBlock(row3 + x));
                Vector128<int> lower = Sse2.MultiplyAddAdjacent(Vector128.WidenLower(pixels01).AsInt16(), weights01)
                    + Sse2.MultiplyAddAdjacent(Vector128.WidenLower(pixels23).AsInt16(), weights23) + offset;
                Vector128<int> upper = Sse2.MultiplyAddAdjacent(Vector128.WidenUpper(pixels01).AsInt16(), weights01)
                    + Sse2.MultiplyAddAdjacent(Vector128.WidenUpper(pixels23).AsInt16(), weights23) + offset;

                Sse2.PackSignedSaturate(lower >> (WeightBits - BlendBits), upper >> (WeightBits - BlendBits)).Store(blended + x);
            }
        }

        /// <summary>
        /// Calculates the pixels of a new row from a blended row and marks those within the tolerance around an integer.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void ResampleRow(short* blended, int* starts, short* weights, int columns, int mean, int tolerance, byte* result, byte* uncertain) {
            Vector128<int> mean4 = Vector128.Create(mean);
            Vector128<int> tolerance4 = Vector128.Create(tolerance);
            Vector128<int> limit = Vector128.Create(2 * tolerance);
            Vector128<int> fraction = Vector128.Create((1 << SumBits) - 1);
            Vector128<int> half = Vector128.Create(1 << (SumBits - 1));

            for (int x = 0; x < columns; x += BlockSize) {
                Vector128<int> lower = SumFourColumns(blended, starts + x, weights + (Taps * x)) + mean4;
                Vector128<int> upper = SumFourColumns(blended, starts + x + 4, weights + (Taps * (x + 4))) + mean4;
                Vector128<short> pixels = Sse2.PackSignedSaturate(lower >> SumBits, upper >> SumBits);
                Sse2.StoreScalar((long*)(result + x), Sse2.PackUnsignedSaturate(pixels, pixels).AsInt64());

                // Everything below 1 is black, so the area around 0 is certain
                Vector128<short> isUncertain = Sse2.PackSignedSaturate(
                    Vector128.LessThan((lower + tolerance4) & fraction, limit) & Vector128.GreaterThan(lower, half),
                    Vector128.LessThan((upper + tolerance4) & fraction, limit) & Vector128.GreaterThan(upper, half));
                uncertain[x / BlockSize] = (byte)Sse2.MoveMask(Sse2.PackSignedSaturate(isUncertain, isUncertain));
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<int> SumFourColumns(short* blended, int* starts, short* weights) {
            Vector128<float> sums01 = Sse2.MultiplyAddAdjacent(LoadTaps(blended + starts[0], blended + starts[1]), Vector128.Load(weights)).AsSingle();
            Vector128<float> sums23 = Sse2.MultiplyAddAdjacent(LoadTaps(blended + starts[2], blended + starts[3]), Vector128.Load(weights + (2 * Taps))).AsSingle();
            return Sse.Shuffle(sums01, sums23, 0b10_00_10_00).AsInt32() + Sse.Shuffle(sums01, sums23, 0b11_01_11_01).AsInt32();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<short> LoadTaps(short* first, short* second) {
            return Sse2.LoadHigh(Sse2.LoadScalarVector128((double*)first), (double*)second).AsInt16();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<byte> LoadBlock(byte* pixels) {
            return Sse2.LoadScalarVector128((long*)pixels).AsByte();
        }

        /// <summary>
        /// Calculates a new row for half the size. All its pixels have the same weights, except for those of row 0 and column 0. The sums are exact.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void HalveRow(byte** rows, short* blended, int width, byte* result, int columns) {
            byte* row0 = rows[0], row1 = rows[1], row2 = rows[2], row3 = rows[3];

            for (int x = 0; x < width; x += Vector<byte>.Count) {
                Vector.Widen(Vector.Load(row0 + x), out Vector<ushort> lower0, out Vector<ushort> upper0);
                Vector.Widen(Vector.Load(row1 + x), out Vector<ushort> lower1, out Vector<ushort> upper1);
                Vector.Widen(Vector.Load(row2 + x), out Vector<ushort> lower2, out Vector<ushort> upper2);
                Vector.Widen(Vector.Load(row3 + x), out Vector<ushort> lower3, out Vector<ushort> upper3);
                BlendForHalf(lower0 + lower3, lower1 + lower2).Store(blended + x);
                BlendForHalf(upper0 + upper3, upper1 + upper2).Store(blended + x + Vector<short>.Count);
            }

            for (int x = 0; x < columns; x += BlockSize) {
                // Pixels 2x - 2 to 2x + 1, which the padding moves to the right by one. Column 0 reads in front of the row and is replaced later.
                short* taps = blended + (2 * x) - 1;
                Vector128<short> pixels = Sse2.PackSignedSaturate(
                    SumFourColumnsForHalf(taps) >> HalfSumBits,
                    SumFourColumnsForHalf(taps + BlockSize) >> HalfSumBits);
                Sse2.StoreScalar((long*)(result + x), Sse2.PackUnsignedSaturate(pixels, pixels).AsInt64());
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector<short> BlendForHalf(Vector<ushort> outer, Vector<ushort> inner) {
            // The difference can be negative and always fits into 16 bits
            return Vector.AsVectorInt16((inner << 3) + inner - outer);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<int> SumFourColumnsForHalf(short* taps) {
            return Sse2.MultiplyAddAdjacent(Vector128.Load(taps + 1), Vector128.Create((short)9))
                - Sse2.MultiplyAddAdjacent(Vector128.Load(taps), Vector128.Create(1).AsInt16())
                - (Vector128.Load(taps + 2).AsInt32() >> 16);
        }

        /// <summary>
        /// The sum that defines the result. Its rounding depends on the order of the operations.
        /// </summary>
        // About 4% of the pixels need this sum. Unoptimized it would take as long as everything else in the first frames
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static byte SumWeightedPixels(byte** rows, int start, double* rowWeights, double* columnWeights) {
            double sum = 0;

            for (int i = 0; i < Taps; i++) {
                byte* row = rows[i] + start;

                for (int j = 0; j < Taps; j++) {
                    sum += rowWeights[i] * columnWeights[j] * row[j];
                }
            }

            return (byte)Math.Max(0, Math.Min(255, sum));
        }
    }
}