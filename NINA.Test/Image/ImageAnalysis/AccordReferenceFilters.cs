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

namespace NINA.Test.Image.ImageAnalysis {

    /// <summary>
    /// Compact copies of the algorithms the Accord.Imaging fork shipped before its kernels were optimized.
    /// They define the expected bytes, so do not "improve" them.
    /// All strides are in samples. Color samples are stored B, G, R(, A).
    /// </summary>
    internal static class AccordReferenceFilters {

        public static void ResizeBicubic(byte[] src, int width, int height, int srcStride, byte[] dst, int newWidth, int newHeight, int dstStride, int channels) {
            double xFactor = (double)width / newWidth;
            double yFactor = (double)height / newHeight;

            for (int y = 0; y < newHeight; y++) {
                double oy = (double)y * yFactor - 0.5;
                int oy1 = (int)oy;
                double dy = oy - (double)oy1;

                for (int x = 0; x < newWidth; x++) {
                    double ox = (double)x * xFactor - 0.5f;
                    int ox1 = (int)ox;
                    double dx = ox - (double)ox1;

                    for (int c = 0; c < channels; c++) {
                        double g = 0;

                        for (int n = -1; n < 3; n++) {
                            double k1 = BiCubicKernel(dy - (double)n);
                            int oy2 = Math.Min(height - 1, Math.Max(0, oy1 + n));

                            for (int m = -1; m < 3; m++) {
                                double k2 = k1 * BiCubicKernel((double)m - dx);
                                int ox2 = Math.Min(width - 1, Math.Max(0, ox1 + m));
                                g += k2 * src[oy2 * srcStride + ox2 * channels + c];
                            }
                        }

                        dst[y * dstStride + x * channels + c] = (byte)Math.Max(0, Math.Min(255, g));
                    }
                }
            }
        }

        private static double BiCubicKernel(double x) {
            x = Math.Abs(x);

            if (x <= 1) {
                return (1.5 * x - 2.5) * x * x + 1;
            }

            return x < 2 ? ((-0.5 * x + 2.5) * x - 4) * x + 2 : 0;
        }

        public static void Convolution(int[] src, int[] dst, int stride, int channels, bool processAlpha, Rectangle rect, int[,] kernel, int divisor, int threshold, bool dynamicDivisorForEdges, int maximum) {
            int size = kernel.GetLength(0);
            int radius = size >> 1;

            for (int y = rect.Top; y < rect.Bottom; y++) {
                for (int x = rect.Left; x < rect.Right; x++) {
                    int p = y * stride + x * channels;

                    for (int c = 0; c < channels; c++) {
                        if (c == 3 && !processAlpha) {
                            dst[p + c] = src[p + c];
                            continue;
                        }

                        long sum = 0;
                        long div = 0;
                        int processed = 0;

                        for (int i = 0; i < size; i++) {
                            for (int j = 0; j < size; j++) {
                                int sx = x + j - radius;
                                int sy = y + i - radius;

                                if (rect.Contains(sx, sy)) {
                                    div += kernel[i, j];
                                    sum += unchecked(kernel[i, j] * src[sy * stride + sx * channels + c]);
                                    processed++;
                                }
                            }
                        }

                        if (processed == size * size || !dynamicDivisorForEdges) {
                            div = divisor;
                        }

                        if (div != 0) {
                            sum /= div;
                        }

                        dst[p + c] = (int)Math.Max(0, Math.Min(maximum, sum + threshold));
                    }
                }
            }
        }
    }
}
