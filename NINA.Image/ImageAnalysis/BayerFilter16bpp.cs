#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using Accord.Imaging;
using Accord.Imaging.Filters;
using NINA.Core.Utility;
using NINA.Image.ImageData;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;

namespace NINA.Image.ImageAnalysis {

    public class BayerFilter16bpp : BayerFilter {
        private const int StripBytes = 128 * 1024;

        public BayerFilter16bpp() : base() {
            // initialize format translation dictionary
            FormatTranslations[System.Drawing.Imaging.PixelFormat.Format16bppGrayScale] = System.Drawing.Imaging.PixelFormat.Format48bppRgb;
        }

        public bool SaveColorChannels { get; set; }

        public bool SaveLumChannel { get; set; }

        public LRGBArrays LRGBArrays { get; private set; }

        /// <summary>
        /// Receives a debayered row of interleaved pixels. Its buffer is reused for the next row.
        /// </summary>
        internal unsafe delegate void RowAction(ushort* rgb, int y);

        /// <summary>
        /// Debayers a frozen Gray16 bitmap without a full size copy of the source or of the result: the source is read in
        /// strips that stay in the cache, and each row is handed over while it is still there.
        /// The rows arrive on several threads and in any order.
        /// </summary>
        internal unsafe void Process(BitmapSource source, RowAction processRow) {
            int width = source.PixelWidth;
            int height = source.PixelHeight;
            int stripRows = Math.Clamp(StripBytes / (width * sizeof(ushort)), 1, height);
            int strips = (height + stripRows - 1) / stripRows;
            int[] pattern = GetFlatPattern(out bool useVectors);

            LRGBArrays = null;
            LRGBArrays arrays = CreateLRGBArrays(width * height);

            fixed (ushort* redPtr = arrays?.Red)
            fixed (ushort* greenPtr = arrays?.Green)
            fixed (ushort* bluePtr = arrays?.Blue)
            fixed (ushort* lumPtr = arrays?.Lum) {
                var planes = new PlanePointers(redPtr, greenPtr, bluePtr, lumPtr);

                // One block for each worker: the gray rows of a strip with one more row on each side for the 3x3 window, then the debayered row.
                // Pooled arrays of this size could keep the memory of released raw data in use, see ScratchMemory
                nuint graySamples = (nuint)(stripRows + 2) * (nuint)width;
                nuint rgbSamples = 3 * (nuint)width;

                Parallel.For(
                    0,
                    strips,
                    CreateParallelOptions(),
                    () => (IntPtr)NativeMemory.Alloc(graySamples + rgbSamples, sizeof(ushort)),
                    (strip, _, memory) => {
                        ushort* gray = (ushort*)memory;
                        ushort* rgb = gray + graySamples;

                        int startY = strip * stripRows;
                        int endY = Math.Min(startY + stripRows, height);
                        int firstRow = Math.Max(startY - 1, 0);
                        int rows = Math.Min(endY + 1, height) - firstRow;

                        source.CopyPixels(
                            new Int32Rect(0, firstRow, width, rows),
                            (IntPtr)gray,
                            rows * width * sizeof(ushort),
                            width * sizeof(ushort));

                        for (int y = startY; y < endY; y++) {
                            // Rows are addressed from the top of the frame, so both buffers get shifted accordingly
                            ProcessRow(
                                y,
                                width,
                                height,
                                gray - (long)firstRow * width,
                                rgb - (long)y * width * 3,
                                width,
                                width * 3,
                                pattern,
                                useVectors,
                                planes);
                            processRow?.Invoke(rgb, y);
                        }

                        return memory;
                    },
                    memory => NativeMemory.Free((void*)memory));
            }

            LRGBArrays = arrays;
        }

        protected override unsafe void ProcessFilter(UnmanagedImage sourceData, UnmanagedImage destinationData) {
            int width = sourceData.Width;
            int height = sourceData.Height;

            ushort* srcPtr = (ushort*)sourceData.ImageData.ToPointer();
            ushort* dstPtr = (ushort*)destinationData.ImageData.ToPointer();
            // Convert byte strides to ushort strides so pointer math stays in 16-bit units.
            // Destination stride must be honored for odd widths because GDI+ pads rows.
            int srcStride = sourceData.Stride / 2;
            int dstStride = destinationData.Stride / 2;

            // The arrays start uninitialized, so they are published only after every element is written.
            LRGBArrays = null;
            LRGBArrays arrays = CreateLRGBArrays(width * height);

            fixed (ushort* redPtr = arrays?.Red)
            fixed (ushort* greenPtr = arrays?.Green)
            fixed (ushort* bluePtr = arrays?.Blue)
            fixed (ushort* lumPtr = arrays?.Lum) {
                var planes = new PlanePointers(redPtr, greenPtr, bluePtr, lumPtr);

                using (MyStopWatch.Measure("Demosaicing")) {
                    if (PerformDemosaicing) {
                        Demosaic(srcPtr, dstPtr, width, height, srcStride, dstStride, planes);
                    } else {
                        CopyPatternToRgb(srcPtr, dstPtr, width, height, srcStride, dstStride, planes);
                    }
                }
            }

            LRGBArrays = arrays;
        }

        private LRGBArrays CreateLRGBArrays(int pixelCount) {
            if (!SaveColorChannels && !SaveLumChannel) {
                return null;
            }

            ushort[] Allocate(bool save) => save ? GC.AllocateUninitializedArray<ushort>(pixelCount) : Array.Empty<ushort>();

            return new LRGBArrays(
                Allocate(SaveLumChannel),
                Allocate(SaveColorChannels),
                Allocate(SaveColorChannels),
                Allocate(SaveColorChannels));
        }

        // The pinned LRGBArrays. A plane that is not saved has a null pointer.
        private readonly unsafe struct PlanePointers {
            public readonly ushort* Red;
            public readonly ushort* Green;
            public readonly ushort* Blue;
            public readonly ushort* Lum;

            public PlanePointers(ushort* red, ushort* green, ushort* blue, ushort* lum) {
                Red = red;
                Green = green;
                Blue = blue;
                Lum = lum;
            }

            // Copies count interleaved pixels to the planes, starting at the given pixel index.
            // The mapping preserves the legacy Red=B, Green=G, Blue=R layout.
            public void Save(ushort* rgb, int index, int count) {
                if (Red != null) {
                    ushort* red = Red + index;
                    ushort* green = Green + index;
                    ushort* blue = Blue + index;
                    ushort* src = rgb;

                    for (int x = 0; x < count; x++, src += 3) {
                        red[x] = src[RGB.B];
                        green[x] = src[RGB.G];
                        blue[x] = src[RGB.R];
                    }
                }

                if (Lum != null) {
                    ushort* lum = Lum + index;
                    ushort* src = rgb;

                    for (int x = 0; x < count; x++, src += 3) {
                        lum[x] = (ushort)((uint)(src[RGB.R] + src[RGB.G] + src[RGB.B]) / 3);
                    }
                }
            }
        }

        private unsafe void CopyPatternToRgb(
            ushort* srcPtr,
            ushort* dstPtr,
            int width,
            int height,
            int srcStride,
            int dstStride,
            PlanePointers planes) {
            // Use stride values expressed in ushorts so row stepping is correct with padding.
            // This is required for odd widths where the destination row has extra alignment bytes.
            ushort* src = srcPtr;
            ushort* dst = dstPtr;

            // Compute per-row padding in ushort units for source and destination.
            // These offsets are applied after each row to skip over alignment bytes.
            int srcOffset = srcStride - width;
            int dstOffset = dstStride - (width * 3);

            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++, src++, dst += 3) {
                    dst[RGB.R] = dst[RGB.G] = dst[RGB.B] = 0;
                    dst[BayerPattern[y & 1, x & 1]] = *src;
                }

                planes.Save(dst - width * 3, y * width, width);

                src += srcOffset;
                dst += dstOffset;
            }
        }

        private unsafe void Demosaic(
            ushort* srcPtr,
            ushort* dstPtr,
            int width,
            int height,
            int srcStride,
            int dstStride,
            PlanePointers planes) {
            int[] flatPattern = GetFlatPattern(out bool useVectors);

            Parallel.For(0, height, CreateParallelOptions(), y => {
                ProcessRow(y, width, height, srcPtr, dstPtr, srcStride, dstStride, flatPattern, useVectors, planes);
            });
        }

        // More threads hardly make it faster, but they cost CPU time and take cores from the rest of the application
        private static ParallelOptions CreateParallelOptions() {
            return new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount - 1, 1, 5) };
        }

        private int[] GetFlatPattern(out bool useVectors) {
            int p00 = BayerPattern[0, 0];
            int p01 = BayerPattern[0, 1];
            int p10 = BayerPattern[1, 0];
            int p11 = BayerPattern[1, 1];

            // RGGB, BGGR, GRBG and GBRG: green on one diagonal, red and blue on the other.
            bool isBayerLayout = (p00 == RGB.G && p11 == RGB.G && IsRedAndBlue(p01, p10))
                || (p01 == RGB.G && p10 == RGB.G && IsRedAndBlue(p00, p11));

            // The interleaving needs the SSSE3 byte shuffle. Its emulation is slower than the generic path.
            useVectors = isBayerLayout && Ssse3.IsSupported;

            return [p00, p01, p10, p11];
        }

        private unsafe void ProcessRow(
            int y,
            int width,
            int height,
            ushort* srcBase,
            ushort* dstBase,
            int srcStride,
            int dstStride,
            int[] pat,
            bool useVectors,
            PlanePointers planes) {
            // Edge pixels do not have a full 3x3 neighborhood. The hot path assumes valid neighbors to avoid per-pixel edge checks.
            if (y == 0 || y == height - 1 || width < 3) {
                for (int x = 0; x < width; x++) {
                    ProcessPixel(x, y, width, height, srcBase, dstBase, srcStride, dstStride, pat, planes);
                }

                return;
            }

            ProcessPixel(0, y, width, height, srcBase, dstBase, srcStride, dstStride, pat, planes);

            if (useVectors) {
                ProcessInnerBayerRow(y, width, height, srcBase, dstBase, srcStride, dstStride, pat, planes);
            } else {
                ProcessInnerRow(y, width, srcBase, dstBase, srcStride, dstStride, pat);

                // Save the planes while the row is still in the cache.
                planes.Save(dstBase + y * dstStride + 3, y * width + 1, width - 2);
            }

            ProcessPixel(width - 1, y, width, height, srcBase, dstBase, srcStride, dstStride, pat, planes);
        }

        private static bool IsRedAndBlue(int first, int second) {
            return (first == RGB.R && second == RGB.B) || (first == RGB.B && second == RGB.R);
        }

        // In the real Bayer layouts the number of samples per color in the 3x3 window is fixed, so each average is a
        // shift or a division by five. Every row holds green and one more color, called sampled here. The other color
        // only occurs in the rows above and below.
        // Handles eight pixels per step. Each 32 bit lane covers two neighbors: the sampled site in its low half and
        // the green site to the right of it in its high half.
        // Skips tiered compilation: ReadyToRun cannot precompile this method, with or without the attribute, so it
        // would start in Tier0. That vector code is slower than the generic path, and a busy PC with few cores can
        // stay in it for several frames.
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static unsafe void ProcessInnerBayerRow(
            int y,
            int width,
            int height,
            ushort* srcBase,
            ushort* dstBase,
            int srcStride,
            int dstStride,
            int[] pat,
            PlanePointers planes) {
            ushort* top = srcBase + (y - 1) * srcStride;
            ushort* mid = srcBase + y * srcStride;
            ushort* bot = srcBase + (y + 1) * srcStride;
            ushort* dst = dstBase + y * dstStride;
            int rowIndex = y * width;

            int patRow = (y & 1) << 1;
            int x = pat[patRow] == RGB.G ? 1 : 2;   // the first inner sampled site
            bool sampledIsBlue = pat[patRow + (x & 1)] == RGB.B;

            if (x == 2) {
                ProcessPixel(1, y, width, height, srcBase, dstBase, srcStride, dstStride, pat, planes);
            }

            for (; x + 8 < width; x += 8) {
                // Column sums of the rows above and below, left to right: x-1, sampled site, green site, x+2.
                Vector128<uint> columnLeft = Low(top + x - 1) + Low(bot + x - 1);
                Vector128<uint> columnSampled = Low(top + x) + Low(bot + x);
                Vector128<uint> columnGreen = High(top + x) + High(bot + x);
                Vector128<uint> columnRight = High(top + x + 1) + High(bot + x + 1);

                Vector128<uint> midLeft = Low(mid + x - 1);
                Vector128<uint> midSampled = Low(mid + x);
                Vector128<uint> midGreen = High(mid + x);
                Vector128<uint> midRight = High(mid + x + 1);

                Vector128<uint> greenAtSampled = (columnSampled + midLeft + midGreen) >>> 2;
                Vector128<uint> otherAtSampled = (columnLeft + columnGreen) >>> 2;
                Vector128<uint> sampledAtGreen = (midSampled + midRight) >>> 1;
                Vector128<uint> greenAtGreen = Divide(midGreen + columnSampled + columnRight, 1f / 5);
                Vector128<uint> otherAtGreen = columnGreen >>> 1;

                Vector128<ushort> sampled = Combine(midSampled, sampledAtGreen);
                Vector128<ushort> green = Combine(greenAtSampled, greenAtGreen);
                Vector128<ushort> other = Combine(otherAtSampled, otherAtGreen);
                Vector128<ushort> blue = sampledIsBlue ? sampled : other;
                Vector128<ushort> red = sampledIsBlue ? other : sampled;

                StoreInterleaved(blue, green, red, dst + x * 3);

                if (planes.Red != null) {
                    blue.Store(planes.Red + rowIndex + x);
                    green.Store(planes.Green + rowIndex + x);
                    red.Store(planes.Blue + rowIndex + x);
                }

                if (planes.Lum != null) {
                    Combine(
                        Divide(midSampled + greenAtSampled + otherAtSampled, 1f / 3),
                        Divide(sampledAtGreen + greenAtGreen + otherAtGreen, 1f / 3)).Store(planes.Lum + rowIndex + x);
                }
            }

            for (; x < width - 1; x++) {
                ProcessPixel(x, y, width, height, srcBase, dstBase, srcStride, dstStride, pat, planes);
            }

            static Vector128<uint> Low(ushort* src) => Vector128.Load(src).AsUInt32() & Vector128.Create(0xFFFFu);

            static Vector128<uint> High(ushort* src) => Vector128.Load(src).AsUInt32() >>> 16;

            static Vector128<ushort> Combine(Vector128<uint> low, Vector128<uint> high) => (low | (high << 16)).AsUInt16();

            // Exact for sums of up to five samples: the rounding error is far smaller than the distance to the next integer.
            static Vector128<uint> Divide(Vector128<uint> sum, float reciprocal) {
                return Vector128.ConvertToInt32Native(Vector128.ConvertToSingle(sum.AsInt32()) * reciprocal).AsUInt32();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static unsafe void StoreInterleaved(Vector128<ushort> first, Vector128<ushort> second, Vector128<ushort> third, ushort* dst) {
            const ushort None = ushort.MaxValue;   // Shuffle returns 0 for an index outside the vector

            (Vector128.Shuffle(first, Vector128.Create((ushort)0, None, None, 1, None, None, 2, None))
                | Vector128.Shuffle(second, Vector128.Create(None, 0, None, None, 1, None, None, 2))
                | Vector128.Shuffle(third, Vector128.Create(None, None, 0, None, None, 1, None, None))).Store(dst);
            (Vector128.Shuffle(first, Vector128.Create(None, 3, None, None, 4, None, None, 5))
                | Vector128.Shuffle(second, Vector128.Create(None, None, 3, None, None, 4, None, None))
                | Vector128.Shuffle(third, Vector128.Create((ushort)2, None, None, 3, None, None, 4, None))).Store(dst + 8);
            (Vector128.Shuffle(first, Vector128.Create(None, None, 6, None, None, 7, None, None))
                | Vector128.Shuffle(second, Vector128.Create((ushort)5, None, None, 6, None, None, 7, None))
                | Vector128.Shuffle(third, Vector128.Create(None, 5, None, None, 6, None, None, 7))).Store(dst + 16);
        }

        private struct ColumnAccum {
            public int s0, s1, s2;   // sums for channels 0,1,2
            public int c0, c1, c2;   // counts for channels 0,1,2
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Acc(ref ColumnAccum col, int ch, ushort v) {
            // ch is pat[...] value: 0,1,2
            switch (ch) {
                case 0:
                    col.s0 += v; col.c0++; break;
                case 1:
                    col.s1 += v; col.c1++; break;
                default:
                    col.s2 += v; col.c2++; break;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private unsafe static void InitColumn(
            ref ColumnAccum col,
            ushort* rowTop,
            ushort* rowMid,
            ushort* rowBot,
            int x,
            int[] pat,
            int baseTop,
            int baseMid,
            int baseBot) {
            // reset accumulators
            col.s0 = col.s1 = col.s2 = 0;
            col.c0 = col.c1 = col.c2 = 0;

            int xp = x & 1;

            // top
            ushort v = rowTop[x];
            int ch = pat[baseTop + xp];
            Acc(ref col, ch, v);

            // middle
            v = rowMid[x];
            ch = pat[baseMid + xp];
            Acc(ref col, ch, v);

            // bottom
            v = rowBot[x];
            ch = pat[baseBot + xp];
            Acc(ref col, ch, v);
        }

        // Process a single interior row using a sliding 3x3 window built from three column accumulators.
        // Text graphic (rows are top/mid/bot, columns are L/C/R at x-1/x/x+1):
        //   rowTop:  a  b  c  d ...
        //   rowMid:  e  f  g  h ...
        //   rowBot:  i  j  k  l ...
        //   cols:    L={a,e,i}  C={b,f,j}  R={c,g,k}
        //   next x:  L<-C, C<-R, R<-{d,h,l}
        // Why faster: only the new right column is recomputed per pixel (3 samples instead of 9),
        // which reduces loads and pattern lookups while keeping the hot loop cache-friendly.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private unsafe void ProcessInnerRow(
            int y,
            int width,
            ushort* srcBase,
            ushort* dstBase,
            int srcStride,
            int dstStride,
            int[] pat) {
            // Pointers to the three rows around y
            ushort* rowTop = srcBase + (y - 1) * srcStride;
            ushort* rowMid = srcBase + y * srcStride;
            ushort* rowBot = srcBase + (y + 1) * srcStride;

            // Row parity bases for Bayer pattern
            int baseTop = ((y - 1) & 1) << 1;   // (yTop & 1) * 2
            int baseMid = (y & 1) << 1;
            int baseBot = ((y + 1) & 1) << 1;

            // Destination pointer: first inner pixel (x = 1), using destination stride.
            // This keeps row alignment correct when GDI+ inserts padding for odd widths.
            ushort* dst = dstBase + (y * dstStride) + 3;

            // Column accumulators for x-1, x, x+1.
            // We reuse two columns each step (L<-C<-R) and recompute only the new right column at x+2.
            // This reduces per-pixel work to 3 new samples and keeps the hot loop fast and cache-friendly.
            ColumnAccum colL = default, colC = default, colR = default, tmp = default;

            // Seed the sliding 3x3 window centered at x = 1 using columns 0, 1, 2
            InitColumn(ref colL, rowTop, rowMid, rowBot, 0, pat, baseTop, baseMid, baseBot);
            InitColumn(ref colC, rowTop, rowMid, rowBot, 1, pat, baseTop, baseMid, baseBot);
            InitColumn(ref colR, rowTop, rowMid, rowBot, 2, pat, baseTop, baseMid, baseBot);

            // Temporary arrays for final sums/counts per channel (stack) to avoid heap allocations
            int* sums = stackalloc int[3];
            int* counts = stackalloc int[3];

            // Track the last inner pixel that still has a full 3x3 neighborhood.
            // We iterate only up to width-3 so newX = x+2 always stays in-bounds.
            // The final inner pixel is handled after the loop to keep the hot loop branch-free.
            // This avoids per-pixel bounds checks and keeps the pipeline predictable.
            int lastInnerX = width - 2;

            for (int x = 1; x < lastInnerX; x++, dst += 3) {
                // Sum the 3x3 window = sum of three columns
                sums[0] = colL.s0 + colC.s0 + colR.s0;
                sums[1] = colL.s1 + colC.s1 + colR.s1;
                sums[2] = colL.s2 + colC.s2 + colR.s2;

                counts[0] = colL.c0 + colC.c0 + colR.c0;
                counts[1] = colL.c1 + colC.c1 + colR.c1;
                counts[2] = colL.c2 + colC.c2 + colR.c2;

                // Use RGB enum indices, same as original code
                dst[RGB.R] = (ushort)(sums[RGB.R] / counts[RGB.R]);
                dst[RGB.G] = (ushort)(sums[RGB.G] / counts[RGB.G]);
                dst[RGB.B] = (ushort)(sums[RGB.B] / counts[RGB.B]);

                // Slide window horizontally by reusing two columns and refreshing the rightmost one
                int newX = x + 2; // new right column at x+2

                tmp = colL;
                colL = colC;
                colC = colR;

                InitColumn(ref tmp, rowTop, rowMid, rowBot, newX, pat, baseTop, baseMid, baseBot);
                colR = tmp;
            }

            // Process the final inner pixel at x = lastInnerX
            sums[0] = colL.s0 + colC.s0 + colR.s0;
            sums[1] = colL.s1 + colC.s1 + colR.s1;
            sums[2] = colL.s2 + colC.s2 + colR.s2;

            counts[0] = colL.c0 + colC.c0 + colR.c0;
            counts[1] = colL.c1 + colC.c1 + colR.c1;
            counts[2] = colL.c2 + colC.c2 + colR.c2;

            dst[RGB.R] = (ushort)(sums[RGB.R] / counts[RGB.R]);
            dst[RGB.G] = (ushort)(sums[RGB.G] / counts[RGB.G]);
            dst[RGB.B] = (ushort)(sums[RGB.B] / counts[RGB.B]);
        }

        // Averages each color over the part of the 3x3 window that lies inside the frame.
        private static unsafe void ProcessPixel(
            int x,
            int y,
            int width,
            int height,
            ushort* srcBase,
            ushort* dstBase,
            int srcStride,
            int dstStride,
            int[] pat,
            PlanePointers planes) {
            ushort* src = srcBase + y * srcStride + x;
            // Use destination stride so borders are written to the correct padded row.
            ushort* dst = dstBase + (y * dstStride) + (x * 3);

            // Stack-allocate the small accumulators to avoid per-pixel GC pressure.
            // Explicitly clear them so each pixel starts from a known state.
            int* vals = stackalloc int[3];
            int* cnts = stackalloc int[3];
            vals[0] = vals[1] = vals[2] = 0;
            cnts[0] = cnts[1] = cnts[2] = 0;

            for (int dy = -1; dy <= 1; dy++) {
                int ny = y + dy;
                if (ny < 0 || ny >= height) continue;

                for (int dx = -1; dx <= 1; dx++) {
                    int nx = x + dx;
                    if (nx < 0 || nx >= width) continue;

                    int bIdx = pat[((ny & 1) << 1) + (nx & 1)];
                    vals[bIdx] += src[dy * srcStride + dx];
                    cnts[bIdx]++;
                }
            }

            dst[RGB.R] = (ushort)(vals[RGB.R] / cnts[RGB.R]);
            dst[RGB.G] = (ushort)(vals[RGB.G] / cnts[RGB.G]);
            dst[RGB.B] = (ushort)(vals[RGB.B] / cnts[RGB.B]);

            planes.Save(dst, y * width + x, 1);
        }
    }
}
