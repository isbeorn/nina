#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using Accord;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace NINA.Image.ImageAnalysis {

    /// <summary>
    /// Connected structures of a black and white image with the same order, rectangles and edge points as those of
    /// <see cref="Accord.Imaging.BlobCounter"/>. That class stores a label for every pixel. Here a structure is a ring of runs, which
    /// are the connected white pixels of a row. The number of a structure is the index of one of its runs.
    /// </summary>
    internal ref struct StructureMap {
        private const int BitsPerWord = 64;

        private readonly int width;
        private readonly int maxRunsPerRow;
        private ScratchMemory.Block memory;
        private Span<Run> runs;
        private int runCount;
        private int rowStart;
        private int y;

        /// <summary>
        /// Starts with room for one run in 24 pixels, about as much memory as the edge detection has just returned. Only noise needs more.
        /// </summary>
        public StructureMap(int width, int height) {
            this.width = width;
            maxRunsPerRow = (width + 1) / 2;
            memory = ScratchMemory.Shared.Rent((width * height) + (maxRunsPerRow * Unsafe.SizeOf<Run>()));
            runs = MemoryMarshal.Cast<byte, Run>(memory.Span);
        }

        public static int GetWordsPerRow(int width) {
            return (width + BitsPerWord - 1) / BitsPerWord;
        }

        /// <summary>
        /// Adds the next row. The first pixel is bit 0 of the first word. Bits behind the last pixel must be 0.
        /// </summary>
        public void AddRow(ReadOnlySpan<ulong> mask) {
            if (runs.Length - runCount < maxRunsPerRow) {
                Grow();
            }

            int above = rowStart;
            int aboveStop = runCount;
            rowStart = runCount;
            runCount += FindRuns(mask, width, y, runs[runCount..]);
            y++;

            for (int i = rowStart; i < runCount; i++) {
                while (above < aboveStop && runs[above].Stop < runs[i].Start) {
                    above++;
                }

                Connect(i, above, aboveStop);
            }
        }

        /// <summary>
        /// Moves on to the next structure. The first one follows -1.
        /// </summary>
        public readonly bool MoveNext(ref int structure) {
            for (structure++; structure < runCount; structure++) {
                if (runs[structure].Label == structure && runs[structure].Parent == structure) {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Gets the rectangle around a structure. It lacks the last row and column, just as the one of a blob.
        /// </summary>
        public readonly Rectangle GetRectangle(int structure) {
            int left = int.MaxValue;
            int top = int.MaxValue;
            int right = 0;
            int bottom = 0;
            int index = structure;

            do {
                ref readonly Run run = ref runs[index];
                left = Math.Min(left, run.Start);
                top = Math.Min(top, run.Y);
                right = Math.Max(right, run.Stop - 1);
                bottom = Math.Max(bottom, run.Y);
                index = run.Next;
            } while (index != structure);

            return Rectangle.FromLTRB(left, top, right, bottom);
        }

        /// <summary>
        /// Replaces the points by the outermost pixels of all rows and columns within the rectangle of the structure. A pixel that is the
        /// first and the last one of its column is contained twice.
        /// </summary>
        public readonly void GetEdgePoints(int structure, Rectangle rectangle, List<IntPoint> points) {
            int[] edges = ArrayPool<int>.Shared.Rent(2 * (rectangle.Width + rectangle.Height));

            try {
                Span<int> left = edges.AsSpan(0, rectangle.Height);
                Span<int> right = edges.AsSpan(rectangle.Height, rectangle.Height);
                Span<int> top = edges.AsSpan(2 * rectangle.Height, rectangle.Width);
                Span<int> bottom = edges.AsSpan((2 * rectangle.Height) + rectangle.Width, rectangle.Width);
                FindEdges(structure, rectangle, left, right, top, bottom);
                points.Clear();

                for (int row = 0; row < left.Length; row++) {
                    if (right[row] < 0) {
                        continue;
                    }

                    points.Add(new IntPoint(rectangle.X + left[row], rectangle.Y + row));

                    if (right[row] != left[row]) {
                        points.Add(new IntPoint(rectangle.X + right[row], rectangle.Y + row));
                    }
                }

                for (int column = 0; column < top.Length; column++) {
                    if (bottom[column] < 0) {
                        continue;
                    }

                    int first = top[column];
                    int last = bottom[column];

                    if (left[first] != column && right[first] != column) {
                        points.Add(new IntPoint(rectangle.X + column, rectangle.Y + first));
                    }

                    if (left[last] != column && right[last] != column) {
                        points.Add(new IntPoint(rectangle.X + column, rectangle.Y + last));
                    }
                }
            } finally {
                ArrayPool<int>.Shared.Return(edges);
            }
        }

        public readonly void Dispose() {
            memory.Dispose();
        }

        private void Grow() {
            ScratchMemory.Block larger = ScratchMemory.Shared.Rent(2 * memory.Span.Length);
            memory.Span.CopyTo(larger.Span);
            memory.Dispose();
            memory = larger;
            runs = MemoryMarshal.Cast<byte, Run>(memory.Span);
        }

        private static int FindRuns(ReadOnlySpan<ulong> mask, int width, int y, Span<Run> runs) {
            int count = 0;
            bool isInRun = false;
            ulong previous = 0;

            for (int i = 0; i < mask.Length; i++) {
                // One bit for each pixel that differs from the one before
                ulong changes = mask[i] ^ ((mask[i] << 1) | (previous >> (BitsPerWord - 1)));
                previous = mask[i];

                for (; changes != 0; changes &= changes - 1) {
                    int x = (i * BitsPerWord) + BitOperations.TrailingZeroCount(changes);

                    if (isInRun) {
                        runs[count++].Stop = x;
                    } else {
                        runs[count].Y = y;
                        runs[count].Start = x;
                    }

                    isInRun = !isInRun;
                }
            }

            if (isInRun) {
                runs[count++].Stop = width;
            }

            return count;
        }

        /// <summary>
        /// Adds a run to the structure above its first pixel and merges that one with the structures above the other pixels. Diagonal
        /// neighbors are connected as well. The steps are those of BlobCounter, because the order of the structures depends on them.
        /// </summary>
        /// <param name="above">First run of the row above that does not end before the pixels next to this run</param>
        private readonly void Connect(int index, int above, int aboveStop) {
            ref Run run = ref runs[index];
            run.Label = index;
            run.Parent = index;
            run.Next = index;

            if (above < aboveStop && runs[above].Start <= run.Start + 1) {
                run.Label = runs[above].Label;
                run.Next = runs[above].Next;
                runs[above].Next = index;
                above++;
            }

            for (; above < aboveStop && runs[above].Start <= run.Stop; above++) {
                Merge(run.Label, runs[above].Label);
            }
        }

        private readonly void Merge(int label1, int label2) {
            int root1 = FindRoot(label1);
            int root2 = FindRoot(label2);

            if (root1 == root2) {
                return;
            }

            if (root1 != label1 && root2 == label2) {
                runs[root2].Parent = root1;
            } else {
                runs[root1].Parent = root2;
            }

            // Turns two rings into one
            (runs[root1].Next, runs[root2].Next) = (runs[root2].Next, runs[root1].Next);
        }

        private readonly int FindRoot(int label) {
            while (runs[label].Parent != label) {
                // Shortens the path for the next search
                runs[label].Parent = runs[runs[label].Parent].Parent;
                label = runs[label].Parent;
            }

            return label;
        }

        /// <summary>
        /// Finds the first and the last pixel of all rows and columns relative to the rectangle. The last one of an empty row or column is -1.
        /// </summary>
        private readonly void FindEdges(int structure, Rectangle rectangle, Span<int> left, Span<int> right, Span<int> top, Span<int> bottom) {
            left.Fill(int.MaxValue);
            right.Fill(-1);
            top.Fill(int.MaxValue);
            bottom.Fill(-1);
            int index = structure;

            do {
                ref readonly Run run = ref runs[index];
                int row = run.Y - rectangle.Y;
                int start = run.Start - rectangle.X;
                int stop = Math.Min(run.Stop - rectangle.X, rectangle.Width);
                index = run.Next;

                if (row >= rectangle.Height || start >= stop) {
                    continue;
                }

                left[row] = Math.Min(left[row], start);
                right[row] = Math.Max(right[row], stop - 1);

                for (int column = start; column < stop; column++) {
                    top[column] = Math.Min(top[column], row);
                    bottom[column] = Math.Max(bottom[column], row);
                }
            } while (index != structure);
        }

        private struct Run {
            public int Y;
            public int Start;

            // First pixel behind the run
            public int Stop;

            // Index of the run that this one got its label from, or its own index
            public int Label;

            // Label of the structure this one was merged with, or its own index. Only used for runs with their own label.
            public int Parent;

            // Next run of the structure in no particular order
            public int Next;
        }
    }
}