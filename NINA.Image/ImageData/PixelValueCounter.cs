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
using System.Runtime.CompilerServices;

namespace NINA.Image.ImageData {

    /// <summary>
    /// Counts how often each pixel value occurs
    /// </summary>
    internal static class PixelValueCounter {
        public const int ValueCount = ushort.MaxValue + 1;

        /// <summary>
        /// Array mapping: pixel value -> total number of occurrences of that pixel value
        /// </summary>
        public static unsafe ReadOnlySpan<int> Count(ushort[] pixels) {
            /* Neighbors are counted in two tables, because a CPU has to wait when it increments a counter that it has just written.
             * Neighbors with the same value are common in dark, bias and saturated areas.
             * Older Intel CPUs also wait when only the lower 12 bits of the addresses match, so the distance of the tables is not a multiple of 4 KB. */
            const int distance = ValueCount + 272;
            var tables = new int[distance + ValueCount];

            fixed (ushort* source = pixels)
            fixed (int* first = tables) {
                int* second = first + distance;
                int i = 0;

                // Loading four pixels at once takes a quarter of the load instructions, of which weak CPUs execute only one per cycle
                for (; i <= pixels.Length - 4; i += 4) {
                    ulong values = *(ulong*)(source + i);
                    Increment(first, (ushort)values);
                    values >>= 16;
                    Increment(second, (ushort)values);
                    values >>= 16;
                    Increment(first, (ushort)values);
                    values >>= 16;
                    Increment(second, values);
                }

                for (; i < pixels.Length; i++) {
                    Increment(first, source[i]);
                }

                for (int value = 0; value < ValueCount; value++) {
                    first[value] += second[value];
                }
            }

            return tables.AsSpan(0, ValueCount);
        }

        /// <summary>
        /// Adds interleaved pixels with three channels to the counts of these channels, which follow each other in the array
        /// </summary>
        public static unsafe void AddInterleaved(ReadOnlySpan<ushort> pixels, int[] counts) {
            fixed (ushort* source = pixels)
            fixed (int* first = counts) {
                int* second = first + ValueCount;
                int* third = second + ValueCount;
                int i = 0;

                // The channels alternate, so one table for each of them is enough here
                for (; i <= pixels.Length - 12; i += 12) {
                    ulong values = *(ulong*)(source + i);
                    Increment(first, (ushort)values);
                    values >>= 16;
                    Increment(second, (ushort)values);
                    values >>= 16;
                    Increment(third, (ushort)values);
                    values >>= 16;
                    Increment(first, values);

                    values = *(ulong*)(source + i + 4);
                    Increment(second, (ushort)values);
                    values >>= 16;
                    Increment(third, (ushort)values);
                    values >>= 16;
                    Increment(first, (ushort)values);
                    values >>= 16;
                    Increment(second, values);

                    values = *(ulong*)(source + i + 8);
                    Increment(third, (ushort)values);
                    values >>= 16;
                    Increment(first, (ushort)values);
                    values >>= 16;
                    Increment(second, (ushort)values);
                    values >>= 16;
                    Increment(third, values);
                }

                for (; i < pixels.Length; i += 3) {
                    Increment(first, source[i]);
                    Increment(second, source[i + 1]);
                    Increment(third, source[i + 2]);
                }
            }
        }

        // Not written as counts[value]++, because the JIT would then calculate the address with an additional instruction
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static unsafe void Increment(int* counts, ulong value) {
            counts[value] = counts[value] + 1;
        }
    }
}
