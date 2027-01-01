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
using System.Buffers;
using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace NINA.Image.ImageAnalysis {

    /// <summary>
    /// Canny edge detection for 8 bit grayscale images with the same output, byte for byte, as the Accord filter and
    /// its variant without blur. Gradients are compared as squared integers. Only blocks of pixels that contain a
    /// gradient above the high threshold and their neighbors are evaluated, because no other pixel survives the hysteresis.
    /// </summary>
    internal static unsafe class CannyKernel {
        private const int BlockWidth = 64;

        /// <summary>
        /// Same result as ApplyInPlace of <see cref="Accord.Imaging.Filters.CannyEdgeDetector"/> or, without
        /// blur, of <see cref="NoBlurCannyEdgeDetector"/>.
        /// </summary>
        public static void DetectEdgesInPlace(Bitmap image, bool applyBlur, byte lowThreshold, byte highThreshold) {
            BitmapData data = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadWrite, PixelFormat.Format8bppIndexed);

            try {
                byte* pixels = (byte*)data.Scan0;
                DetectEdges(pixels, data.Stride, pixels, data.Stride, data.Width, data.Height, applyBlur, lowThreshold, highThreshold);
            } finally {
                image.UnlockBits(data);
            }
        }

        /// <summary>
        /// The one pixel wide border of the destination is an input as well: a weak edge next to a border pixel of at least
        /// the high threshold is kept. The border is black afterwards. Source and destination may overlap, because the
        /// source is copied before the first write.
        /// </summary>
        public static void DetectEdges(byte* source, int sourceStride, byte* destination, int destinationStride, int width, int height, bool applyBlur, byte lowThreshold, byte highThreshold) {
            if (width <= 0 || height <= 0) {
                return;
            }

            int maximaCount = BlocksPerRow(width) * height;
            int sumCount = GaussianBlur5x5.RowCount * width;
            using ScratchMemory.Block scratch = ScratchMemory.Shared.Rent((maximaCount * sizeof(int)) + (sumCount * sizeof(ushort)) + (width * height));

            fixed (byte* memory = scratch.Span) {
                // Largest element size first, so that all values are aligned
                int* maxima = (int*)memory;
                ushort* sums = (ushort*)(maxima + maximaCount);
                byte* input = (byte*)(sums + sumCount);

                for (int y = 0; y < height; y++) {
                    byte* row = input + ((long)y * width);

                    if (applyBlur) {
                        GaussianBlur5x5.BlurRow(source, sourceStride, width, height, y, sums, row);
                    } else {
                        new ReadOnlySpan<byte>(source + ((long)y * sourceStride), width).CopyTo(new Span<byte>(row, width));
                    }

                    if (y >= 2) {
                        FindBlockMaxima(input, width, y - 1, maxima);
                    }
                }

                new EdgeTracer(input, destination, destinationStride, width, height, maxima, lowThreshold, highThreshold).Run();
            }
        }

        private static int BlocksPerRow(int width) {
            return (width / BlockWidth) + 1;
        }

        /// <summary>
        /// Stores the largest squared gradient of every block of row y. The first block starts at the first inner pixel.
        /// </summary>
        // Vector operations are slow calls until a method is optimized, which would affect the first frames
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void FindBlockMaxima(byte* source, int width, int y, int* blockMaxima) {
            int stop = width - 1;
            byte* row = source + ((long)y * width);
            int* maxima = blockMaxima + ((long)y * BlocksPerRow(width));

            for (int blockStart = 1; blockStart < stop; blockStart += BlockWidth) {
                int blockStop = Math.Min(stop, blockStart + BlockWidth);
                int maximum = 0;
                int x = blockStart;

                if (Sse2.IsSupported) {
                    Vector128<int> maximum4 = Vector128<int>.Zero;

                    for (; x <= blockStop - Vector128<short>.Count; x += Vector128<short>.Count) {
                        GetGradients(row + x, width, out Vector128<short> gx, out Vector128<short> gy);
                        maximum4 = Vector128.Max(maximum4, Vector128.Max(SquareSumLower(gx, gy), SquareSumUpper(gx, gy)));
                    }

                    for (int i = 0; i < Vector128<int>.Count; i++) {
                        maximum = Math.Max(maximum, maximum4.GetElement(i));
                    }
                }

                for (; x < blockStop; x++) {
                    GetGradient(row + x, width, out int gx, out int gy);
                    maximum = Math.Max(maximum, (gx * gx) + (gy * gy));
                }

                maxima[(blockStart - 1) / BlockWidth] = maximum;
            }
        }

        private static void GetGradient(byte* p, int stride, out int gx, out int gy) {
            int diagonal1 = p[stride + 1] - p[-stride - 1];
            int diagonal2 = p[-stride + 1] - p[stride - 1];
            gx = diagonal1 + diagonal2 + (2 * (p[1] - p[-1]));
            gy = diagonal2 - diagonal1 + (2 * (p[-stride] - p[stride]));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void GetGradients(byte* p, int stride, out Vector128<short> gx, out Vector128<short> gy) {
            Vector128<short> diagonal1 = LoadWidened(p + stride + 1) - LoadWidened(p - stride - 1);
            Vector128<short> diagonal2 = LoadWidened(p - stride + 1) - LoadWidened(p + stride - 1);
            Vector128<short> horizontal = LoadWidened(p + 1) - LoadWidened(p - 1);
            Vector128<short> vertical = LoadWidened(p - stride) - LoadWidened(p + stride);
            gx = diagonal1 + diagonal2 + horizontal + horizontal;
            gy = diagonal2 - diagonal1 + vertical + vertical;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<short> LoadWidened(byte* pixels) {
            return Vector128.WidenLower(Vector128.CreateScalarUnsafe(Unsafe.ReadUnaligned<ulong>(pixels)).AsByte()).AsInt16();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<int> SquareSumLower(Vector128<short> gx, Vector128<short> gy) {
            Vector128<short> pairs = Sse2.UnpackLow(gx, gy);
            return Sse2.MultiplyAddAdjacent(pairs, pairs);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<int> SquareSumUpper(Vector128<short> gx, Vector128<short> gy) {
            Vector128<short> pairs = Sse2.UnpackHigh(gx, gy);
            return Sse2.MultiplyAddAdjacent(pairs, pairs);
        }

        /// <summary>
        /// Non maximum suppression and hysteresis. The state of a block is a bit mask with one bit per pixel. Every row of
        /// masks has an additional word on both sides, so that the bits next to the inner pixels belong to the border.
        /// </summary>
        private readonly struct EdgeTracer {
            // pixels of a block, the neighbor on each side and room to compute gradients in steps of 8
            private const int GradientWidth = 80;

            private readonly byte* source;
            private readonly byte* destination;
            private readonly int destinationStride;
            private readonly int width;
            private readonly int height;
            private readonly int* blockMaxima;
            private readonly byte highThreshold;

            private readonly int innerWidth;
            private readonly int blockCount;
            private readonly float maximum;
            private readonly int weakLimit;
            private readonly int strongLimit;

            public EdgeTracer(byte* source, byte* destination, int destinationStride, int width, int height, int* blockMaxima, byte lowThreshold, byte highThreshold) {
                this.source = source;
                this.destination = destination;
                this.destinationStride = destinationStride;
                this.width = width;
                this.height = height;
                this.blockMaxima = blockMaxima;
                this.highThreshold = highThreshold;
                innerWidth = Math.Max(0, width - 2);
                blockCount = (innerWidth + BlockWidth - 1) / BlockWidth;

                int squaredMaximum = 0;
                for (int y = 1; y < height - 1; y++) {
                    for (int block = 0; block < blockCount; block++) {
                        squaredMaximum = Math.Max(squaredMaximum, GetMaximum(y, block));
                    }
                }

                maximum = (float)Math.Sqrt(squaredMaximum);
                weakLimit = FindSmallestGradient(lowThreshold, squaredMaximum);
                strongLimit = FindSmallestGradient(highThreshold, squaredMaximum);
            }

            public void Run() {
                int wordsPerRow = blockCount + 2;
                ulong[] masks = ArrayPool<ulong>.Shared.Rent(6 * wordsPerRow);

                try {
                    fixed (ulong* words = masks) {
                        var above = new RowMasks(words, wordsPerRow);
                        var current = new RowMasks(words + (2 * wordsPerRow), wordsPerRow);
                        var below = new RowMasks(words + (4 * wordsPerRow), wordsPerRow);

                        MarkBorderRow(0, current);

                        for (int y = 1; y < height; y++) {
                            if (y < height - 1) {
                                MarkStrongPixels(y, below);
                            } else {
                                MarkBorderRow(y, below);
                            }

                            if (y > 1) {
                                WriteRow(y - 1, above, current, below);
                            }

                            (above, current, below) = (current, below, above);
                        }
                    }
                } finally {
                    ArrayPool<ulong>.Shared.Return(masks);
                }

                ClearBorder();
            }

            private int GetMaximum(int y, int block) {
                return blockMaxima[((long)y * BlocksPerRow(width)) + block];
            }

            /// <summary>
            /// The scaled value never decreases with the gradient, so a threshold on it is a limit for the squared gradient.
            /// </summary>
            private int FindSmallestGradient(byte threshold, int squaredMaximum) {
                if (squaredMaximum == 0) {
                    // no edges in a blank image
                    return int.MaxValue;
                }

                int low = 0;
                int high = squaredMaximum;

                while (low < high) {
                    int middle = low + ((high - low) / 2);
                    if (Scale(middle) >= threshold) {
                        high = middle;
                    } else {
                        low = middle + 1;
                    }
                }

                return low;
            }

            private byte Scale(int squaredGradient) {
                return (byte)((float)Math.Sqrt(squaredGradient) / maximum * 255);
            }

            private void MarkBorderRow(int y, RowMasks masks) {
                masks.ClearStrong();

                for (int x = 0; x < width; x++) {
                    MarkBorderPixel(x, y, masks);
                }
            }

            /// <summary>
            /// Border pixels still have their original value and take part in the hysteresis with it.
            /// </summary>
            private void MarkBorderPixel(int x, int y, RowMasks masks) {
                if (destination[((long)y * destinationStride) + x] >= highThreshold) {
                    masks.MarkStrong(x);
                }
            }

            private void MarkStrongPixels(int y, RowMasks masks) {
                masks.ClearStrong();

                for (int block = 0; block < blockCount; block++) {
                    if (GetMaximum(y, block) >= strongLimit) {
                        FindEdges(y, block, out masks.Strong[block + 1], out masks.Weak[block + 1]);
                    }
                }

                MarkBorderPixel(0, y, masks);
                MarkBorderPixel(width - 1, y, masks);
            }

            /// <summary>
            /// Writes the strong pixels of a row and the weak ones with a strong neighbor.
            /// </summary>
            private void WriteRow(int y, RowMasks above, RowMasks current, RowMasks below) {
                byte* row = destination + ((long)y * destinationStride);
                byte* sourceRow = source + ((long)y * width);
                new Span<byte>(row + 1, innerWidth).Clear();

                for (int block = 0; block < blockCount; block++) {
                    int word = block + 1;
                    ulong strong = above.Strong[word] | current.Strong[word] | below.Strong[word];
                    ulong strongLeft = above.Strong[word - 1] | current.Strong[word - 1] | below.Strong[word - 1];
                    ulong strongRight = above.Strong[word + 1] | current.Strong[word + 1] | below.Strong[word + 1];
                    ulong nextToStrong = strong | (strong << 1) | (strong >> 1) | (strongLeft >> 63) | (strongRight << 63);

                    if (nextToStrong == 0) {
                        continue;
                    }

                    ulong weak = 0;
                    if (GetMaximum(y, block) >= strongLimit) {
                        weak = current.Weak[word];
                    } else if (GetMaximum(y, block) >= weakLimit) {
                        FindEdges(y, block, out _, out weak);
                    }

                    ulong edges = current.Strong[word] | (weak & nextToStrong);
                    int remainingWidth = innerWidth - (block * BlockWidth);
                    if (remainingWidth < BlockWidth) {
                        edges &= (1UL << remainingWidth) - 1;
                    }

                    for (; edges != 0; edges &= edges - 1) {
                        int x = (block * BlockWidth) + BitOperations.TrailingZeroCount(edges) + 1;
                        GetGradient(sourceRow + x, width, out int gx, out int gy);
                        row[x] = Scale((gx * gx) + (gy * gy));
                    }
                }
            }

            /// <summary>
            /// Finds the pixels of a block that are at least as large as both neighbors across the edge.
            /// </summary>
            // Only matters with ReadyToRun, the precompiled version of this method is several times slower
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            private void FindEdges(int y, int block, out ulong strong, out ulong weak) {
                int* above = stackalloc int[GradientWidth];
                int* current = stackalloc int[GradientWidth];
                int* below = stackalloc int[GradientWidth];
                short* gx = stackalloc short[GradientWidth];
                short* gy = stackalloc short[GradientWidth];
                Vector128<int> weakLimit4 = Vector128.Create(weakLimit);
                Vector128<int> strongLimit4 = Vector128.Create(strongLimit);

                ReadGradients(y - 1, block, above, gx, gy);
                ReadGradients(y + 1, block, below, gx, gy);
                ReadGradients(y, block, current, gx, gy);
                strong = 0;
                weak = 0;

                for (int i = 0; i < BlockWidth; i += Vector128<int>.Count) {
                    int x = i + 1;
                    Vector128<int> gx4 = Vector128.WidenLower(Vector128.Load(gx + x));
                    Vector128<int> gy4 = Vector128.WidenLower(Vector128.Load(gy + x));
                    Vector128<float> a = Vector128.Abs(Vector128.ConvertToSingle(gx4));
                    Vector128<float> b = Vector128.Abs(Vector128.ConvertToSingle(gy4));

                    // tan(22.5 degrees) is sqrt(2) - 1 and tan(67.5 degrees) is sqrt(2) + 1. Both are irrational, so
                    // integer gradients never lie on a limit between two directions. All values are exact as float.
                    Vector128<float> limit = 2f * a * a;
                    Vector128<int> isHorizontal = Vector128.LessThan((a + b) * (a + b), limit).AsInt32();
                    Vector128<int> isDiagonal = Vector128.LessThan((b - a) * (b - a), limit).AsInt32();
                    Vector128<int> hasSameSign = Vector128.GreaterThanOrEqual(gx4 ^ gy4, Vector128<int>.Zero);

                    Vector128<int> horizontal = Vector128.Max(Vector128.Load(current + x - 1), Vector128.Load(current + x + 1));
                    Vector128<int> vertical = Vector128.Max(Vector128.Load(above + x), Vector128.Load(below + x));
                    Vector128<int> rising = Vector128.Max(Vector128.Load(below + x - 1), Vector128.Load(above + x + 1));
                    Vector128<int> falling = Vector128.Max(Vector128.Load(above + x - 1), Vector128.Load(below + x + 1));

                    Vector128<int> neighbor = Vector128.ConditionalSelect(isDiagonal, Vector128.ConditionalSelect(hasSameSign, rising, falling), vertical);
                    neighbor = Vector128.ConditionalSelect(isHorizontal, horizontal, neighbor);

                    Vector128<int> center = Vector128.Load(current + x);
                    Vector128<int> isMaximum = Vector128.GreaterThanOrEqual(center, neighbor);
                    weak |= (ulong)(isMaximum & Vector128.GreaterThanOrEqual(center, weakLimit4)).ExtractMostSignificantBits() << i;
                    strong |= (ulong)(isMaximum & Vector128.GreaterThanOrEqual(center, strongLimit4)).ExtractMostSignificantBits() << i;
                }
            }

            /// <summary>
            /// Reads the squared gradients of a block and of the pixel on each side. They stay 0 outside of the inner pixels.
            /// </summary>
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            private void ReadGradients(int y, int block, int* squaredGradients, short* gx, short* gy) {
                if (y == 0 || y == height - 1) {
                    return;
                }

                byte* row = source + ((long)y * width);
                int start = block * BlockWidth;
                int stop = Math.Min(width - 1, start + BlockWidth + 2);
                int x = Math.Max(1, start);

                if (Sse2.IsSupported) {
                    for (; x < stop && x <= width - 1 - Vector128<short>.Count; x += Vector128<short>.Count) {
                        int i = x - start;
                        GetGradients(row + x, width, out Vector128<short> gx8, out Vector128<short> gy8);
                        gx8.Store(gx + i);
                        gy8.Store(gy + i);
                        SquareSumLower(gx8, gy8).Store(squaredGradients + i);
                        SquareSumUpper(gx8, gy8).Store(squaredGradients + i + Vector128<int>.Count);
                    }
                }

                for (; x < stop; x++) {
                    int i = x - start;
                    GetGradient(row + x, width, out int gxValue, out int gyValue);
                    gx[i] = (short)gxValue;
                    gy[i] = (short)gyValue;
                    squaredGradients[i] = (gxValue * gxValue) + (gyValue * gyValue);
                }
            }

            private void ClearBorder() {
                new Span<byte>(destination, width).Clear();
                new Span<byte>(destination + ((long)(height - 1) * destinationStride), width).Clear();

                for (int y = 1; y < height - 1; y++) {
                    byte* row = destination + ((long)y * destinationStride);
                    row[0] = 0;
                    row[width - 1] = 0;
                }
            }
        }

        /// <summary>
        /// Bit masks of one row. Bit 0 of word 1 belongs to the first inner pixel. The weak mask is only set for blocks
        /// that contain a gradient above the high threshold.
        /// </summary>
        private readonly struct RowMasks {
            private readonly int wordsPerRow;

            public RowMasks(ulong* words, int wordsPerRow) {
                this.wordsPerRow = wordsPerRow;
                Strong = words;
                Weak = words + wordsPerRow;
            }

            public ulong* Strong { get; }

            public ulong* Weak { get; }

            public void ClearStrong() {
                new Span<ulong>(Strong, wordsPerRow).Clear();
            }

            public void MarkStrong(int x) {
                Strong[(x + BlockWidth - 1) / BlockWidth] |= 1UL << ((x - 1) & (BlockWidth - 1));
            }
        }
    }
}