#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using Accord.Imaging;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace NINA.Image.ImageAnalysis {

    /// <summary>
    /// Finds the structures of an edge image with the same result as <see cref="Accord.Imaging.Filters.SISThreshold"/>,
    /// <see cref="Accord.Imaging.Filters.BinaryDilation3x3"/> and <see cref="BlobCounter"/>. The black and white image between these steps
    /// has one bit per pixel and never exists as a whole.
    /// </summary>
    internal static unsafe class StructureKernel {
        private const int BitsPerWord = 64;

        /// <summary>
        /// The result has to be disposed.
        /// </summary>
        public static StructureMap FindStructures(Bitmap edges) {
            if (edges.Width < 3 || edges.Height < 3) {
                throw new InvalidImagePropertiesException("The image has to be at least 3x3 in size.");
            }

            BitmapData data = edges.LockBits(new Rectangle(Point.Empty, edges.Size), ImageLockMode.ReadOnly, PixelFormat.Format8bppIndexed);

            try {
                byte* pixels = (byte*)data.Scan0;
                byte threshold = CalculateThreshold(pixels, data.Stride, data.Width, data.Height);
                return FindStructures(pixels, data.Stride, data.Width, data.Height, threshold);
            } finally {
                edges.UnlockBits(data);
            }
        }

        private static StructureMap FindStructures(byte* pixels, int stride, int width, int height, byte threshold) {
            int wordsPerRow = StructureMap.GetWordsPerRow(width);
            ulong lastPixels = ulong.MaxValue >> ((wordsPerRow * BitsPerWord) - width);

            // Three rows of the image with an empty word on both sides
            int rowLength = wordsPerRow + 2;
            Span<ulong> masks = new ulong[3 * rowLength];
            Span<ulong> dilated = new ulong[wordsPerRow];
            FindBrightPixels(pixels, width, threshold, masks.Slice(1, wordsPerRow));

            var structures = new StructureMap(width, height);
            for (int y = 0; y < height; y++) {
                Span<ulong> above = masks.Slice((y + 2) % 3 * rowLength, rowLength);
                Span<ulong> current = masks.Slice(y % 3 * rowLength, rowLength);
                Span<ulong> below = masks.Slice((y + 1) % 3 * rowLength, rowLength);

                if (y < height - 1) {
                    FindBrightPixels(pixels + ((y + 1L) * stride), width, threshold, below[1..^1]);
                } else {
                    below.Clear();
                }

                Dilate(above, current, below, dilated);
                dilated[^1] &= lastPixels;
                structures.AddRow(dilated);
            }

            return structures;
        }

        /// <summary>
        /// Mean of the inner pixels weighted with their gradient. Without any gradient the threshold is 0 and the whole image is one structure.
        /// </summary>
        // Vector operations are slow calls until a method is optimized, which would affect the first frames
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static byte CalculateThreshold(byte* pixels, int stride, int width, int height) {
            long weightSum = 0;
            long weightedSum = 0;

            for (int y = 1; y < height - 1; y++) {
                byte* row = pixels + ((long)y * stride);
                Vector<uint> rowWeights = Vector<uint>.Zero;
                Vector<uint> rowWeighted = Vector<uint>.Zero;
                int x = 1;

                for (; x < width - Vector<byte>.Count; x += Vector<byte>.Count) {
                    Vector<byte> left = Vector.Load(row + x - 1);
                    Vector<byte> right = Vector.Load(row + x + 1);
                    Vector<byte> above = Vector.Load(row + x - stride);
                    Vector<byte> below = Vector.Load(row + x + stride);

                    // Most of an edge image is black
                    if (((left ^ right) | (above ^ below)) == Vector<byte>.Zero) {
                        continue;
                    }

                    Vector<byte> horizontal = Vector.Max(left, right) - Vector.Min(left, right);
                    Vector<byte> vertical = Vector.Max(above, below) - Vector.Min(above, below);
                    Vector.Widen(Vector.Max(horizontal, vertical), out Vector<ushort> weightLower, out Vector<ushort> weightUpper);
                    Vector.Widen(Vector.Load(row + x), out Vector<ushort> pixelLower, out Vector<ushort> pixelUpper);
                    rowWeights += AddPairs(weightLower + weightUpper);
                    rowWeighted += AddPairs(weightLower * pixelLower) + AddPairs(weightUpper * pixelUpper);
                }

                for (int i = 0; i < Vector<uint>.Count; i++) {
                    weightSum += rowWeights[i];
                    weightedSum += rowWeighted[i];
                }

                for (; x < width - 1; x++) {
                    int weight = Math.Max(Math.Abs(row[x + 1] - row[x - 1]), Math.Abs(row[x + stride] - row[x - stride]));
                    weightSum += weight;
                    weightedSum += weight * row[x];
                }
            }

            return weightSum == 0 ? (byte)0 : (byte)((double)weightedSum / weightSum);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector<uint> AddPairs(Vector<ushort> values) {
            Vector<uint> pairs = Vector.AsVectorUInt32(values);
            return (pairs & new Vector<uint>(ushort.MaxValue)) + (pairs >>> 16);
        }

        /// <summary>
        /// Sets the bits of all pixels that reach the threshold.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void FindBrightPixels(byte* row, int width, byte threshold, Span<ulong> mask) {
            Vector512<byte> threshold64 = Vector512.Create(threshold);
            int fullWords = width / BitsPerWord;

            for (int i = 0; i < fullWords; i++) {
                mask[i] = Vector512.GreaterThanOrEqual(Vector512.Load(row + (i * BitsPerWord)), threshold64).ExtractMostSignificantBits();
            }

            int remaining = width % BitsPerWord;
            if (remaining > 0) {
                byte* lastPixels = stackalloc byte[BitsPerWord];
                new ReadOnlySpan<byte>(row + width - remaining, remaining).CopyTo(new Span<byte>(lastPixels, remaining));
                ulong bits = Vector512.GreaterThanOrEqual(Vector512.Load(lastPixels), threshold64).ExtractMostSignificantBits();
                mask[fullWords] = bits & ((1UL << remaining) - 1);
            }
        }

        /// <summary>
        /// Sets the bits of all pixels with at least one of the 3x3 pixels around them set.
        /// </summary>
        private static void Dilate(ReadOnlySpan<ulong> above, ReadOnlySpan<ulong> current, ReadOnlySpan<ulong> below, Span<ulong> dilated) {
            ulong left = 0;
            ulong center = above[1] | current[1] | below[1];

            for (int i = 0; i < dilated.Length; i++) {
                ulong right = above[i + 2] | current[i + 2] | below[i + 2];
                dilated[i] = center | (center << 1) | (center >> 1) | (left >> (BitsPerWord - 1)) | (right << (BitsPerWord - 1));
                left = center;
                center = right;
            }
        }
    }
}