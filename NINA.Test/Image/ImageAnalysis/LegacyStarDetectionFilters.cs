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
using System.Collections.Generic;

namespace NINA.Test.Image.ImageAnalysis {

    /// <summary>
    /// Frozen reference implementations of filters that NINA.Image replaced with faster kernels. The kernels have to
    /// produce the same bytes. Images are arrays of rows without padding.
    /// </summary>
    internal static class LegacyStarDetectionFilters {

        /// <summary>
        /// Algorithm of NoBlurCannyEdgeDetector up to 3.3.0.1075, equal to the steps after the blur in the Accord filter.
        /// The destination is an input because the hysteresis reads its border.
        /// </summary>
        public static void DetectEdges(byte[] source, byte[] destination, int width, int height, byte lowThreshold, byte highThreshold) {
            var gradients = new float[width, height];
            var orientations = new int[width, height];
            var maxGradient = float.NegativeInfinity;

            int Source(int x, int y) => source[(y * width) + x];

            for (int y = 1; y < height - 1; y++) {
                for (int x = 1; x < width - 1; x++) {
                    int gx = Source(x + 1, y - 1) + Source(x + 1, y + 1) - Source(x - 1, y - 1) - Source(x - 1, y + 1)
                        + (2 * (Source(x + 1, y) - Source(x - 1, y)));
                    int gy = Source(x - 1, y - 1) + Source(x + 1, y - 1) - Source(x - 1, y + 1) - Source(x + 1, y + 1)
                        + (2 * (Source(x, y - 1) - Source(x, y + 1)));

                    gradients[x, y] = (float)Math.Sqrt((gx * gx) + (gy * gy));
                    maxGradient = Math.Max(maxGradient, gradients[x, y]);
                    orientations[x, y] = GetOrientation(gx, gy);
                }
            }

            for (int y = 1; y < height - 1; y++) {
                for (int x = 1; x < width - 1; x++) {
                    var (left, right) = orientations[x, y] switch {
                        0 => (gradients[x - 1, y], gradients[x + 1, y]),
                        45 => (gradients[x - 1, y + 1], gradients[x + 1, y - 1]),
                        90 => (gradients[x, y + 1], gradients[x, y - 1]),
                        _ => (gradients[x + 1, y + 1], gradients[x - 1, y - 1])
                    };
                    var isSuppressed = gradients[x, y] < left || gradients[x, y] < right;
                    destination[(y * width) + x] = isSuppressed ? (byte)0 : (byte)(gradients[x, y] / maxGradient * 255);
                }
            }

            for (int y = 1; y < height - 1; y++) {
                for (int x = 1; x < width - 1; x++) {
                    int i = (y * width) + x;
                    if (destination[i] >= highThreshold) {
                        continue;
                    }

                    if (destination[i] < lowThreshold
                        || (destination[i - 1] < highThreshold && destination[i + 1] < highThreshold
                            && destination[i - width - 1] < highThreshold && destination[i - width] < highThreshold && destination[i - width + 1] < highThreshold
                            && destination[i + width - 1] < highThreshold && destination[i + width] < highThreshold && destination[i + width + 1] < highThreshold)) {
                        destination[i] = 0;
                    }
                }
            }

            for (int x = 0; x < width; x++) {
                destination[x] = 0;
                destination[((height - 1) * width) + x] = 0;
            }

            for (int y = 0; y < height; y++) {
                destination[y * width] = 0;
                destination[(y * width) + width - 1] = 0;
            }
        }

        /// <summary>
        /// Algorithm of the first FastGaussianBlur.Process call on an instance up to 3.3.0.1075, without the parallel loops.
        /// </summary>
        public static byte[] BoxBlurThreeTimes(byte[] image, int width, int height, int radial) {
            var source = (byte[])image.Clone();
            var destination = new byte[image.Length];
            var radii = GetBoxRadii(radial);

            BoxBlur(source, destination, width, height, radii[0]);
            BoxBlur(destination, source, width, height, radii[1]);
            BoxBlur(source, destination, width, height, radii[2]);
            return destination;
        }

        private static int GetOrientation(int gx, int gy) {
            if (gx == 0) {
                return gy == 0 ? 0 : 90;
            }

            double ratio = (double)gy / gx;
            double angle = ratio < 0
                ? 180 - (Math.Atan(-ratio) * (180.0 / Math.PI))
                : Math.Atan(ratio) * (180.0 / Math.PI);

            return angle switch {
                < 22.5 => 0,
                < 67.5 => 45,
                < 112.5 => 90,
                < 157.5 => 135,
                _ => 0
            };
        }

        private static int[] GetBoxRadii(int sigma) {
            const int n = 3;
            var lower = (int)Math.Floor(Math.Sqrt((12 * sigma * sigma / n) + 1));
            if (lower % 2 == 0) {
                lower--;
            }

            var count = Math.Round((double)((12 * sigma * sigma) - (n * lower * lower) - (4 * n * lower) - (3 * n)) / ((-4 * lower) - 4));
            var radii = new List<int>();
            for (var i = 0; i < n; i++) {
                radii.Add(((i < count ? lower : lower + 2) - 1) / 2);
            }

            return radii.ToArray();
        }

        private static void BoxBlur(byte[] source, byte[] destination, int width, int height, int radius) {
            source.CopyTo(destination, 0);

            for (int y = 0; y < height; y++) {
                BoxBlurLine(destination, source, y * width, 1, width, radius);
            }

            for (int x = 0; x < width; x++) {
                BoxBlurLine(source, destination, x, width, height, radius);
            }
        }

        private static void BoxBlurLine(byte[] source, byte[] destination, int start, int step, int length, int radius) {
            var factor = (double)1 / (radius + radius + 1);
            var output = start;
            var left = start;
            var right = start + (radius * step);
            var first = source[start];
            var last = source[start + ((length - 1) * step)];
            var sum = (radius + 1) * first;

            void Write() {
                destination[output] = (byte)Math.Floor(sum * factor);
                output += step;
            }

            for (var j = 0; j < radius; j++) {
                sum += source[start + (j * step)];
            }

            for (var j = 0; j <= radius; j++) {
                sum += source[right] - first;
                right += step;
                Write();
            }

            for (var j = radius + 1; j < length - radius; j++) {
                sum += source[right] - source[left];
                right += step;
                left += step;
                Write();
            }

            for (var j = length - radius; j < length; j++) {
                sum += last - source[left];
                left += step;
                Write();
            }
        }
    }
}