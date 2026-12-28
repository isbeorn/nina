// AForge Image Processing Library
// AForge.NET framework
// http://www.aforgenet.com/framework/
//
// Copyright © AForge.NET, 2005-2011
// contacts@aforgenet.com
//
// Accord Imaging Library
// The Accord.NET Framework
// http://accord-framework.net
//
// Copyright © César Souza, 2009-2017
// cesarsouza at gmail.com
//
//    This library is free software; you can redistribute it and/or
//    modify it under the terms of the GNU Lesser General Public
//    License as published by the Free Software Foundation; either
//    version 2.1 of the License, or (at your option) any later version.
//
//    This library is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
//    Lesser General Public License for more details.
//
//    You should have received a copy of the GNU Lesser General Public
//    License along with this library; if not, write to the Free Software
//    Foundation, Inc., 51 Franklin St, Fifth Floor, Boston, MA  02110-1301  USA
//

namespace Accord.Imaging.Filters
{
    using System;
    using System.Collections.Generic;
    using System.Drawing;
    using System.Drawing.Imaging;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// Resize image using bicubic interpolation algorithm.
    /// </summary>
    /// 
    /// <remarks><para>The class implements image resizing filter using bicubic
    /// interpolation algorithm. It uses bicubic kernel W(x) as described on
    /// <a href="http://en.wikipedia.org/wiki/Bicubic_interpolation#Bicubic_convolution_algorithm">Wikipedia</a>
    /// (coefficient <b>a</b> is set to <b>-0.5</b>).</para>
    /// 
    /// <para>The filter accepts 8 grayscale images and 24 bpp
    /// color images for processing.</para>
    /// 
    /// <para>Sample usage:</para>
    /// <code>
    /// // create filter
    /// ResizeBicubic filter = new ResizeBicubic( 400, 300 );
    /// // apply the filter
    /// Bitmap newImage = filter.Apply( image );
    /// </code>
    /// 
    /// <para><b>Initial image:</b></para>
    /// <img src="..\images\imaging\sample9.png" width="320" height="240" />
    /// <para><b>Result image:</b></para>
    /// <img src="..\images\imaging\resize_bicubic.png" width="400" height="300" />
    /// </remarks>
    /// 
    /// <seealso cref="ResizeNearestNeighbor"/>
    /// <seealso cref="ResizeBilinear"/>
    ///
    public class ResizeBicubic : BaseResizeFilter
    {
        // format translation dictionary
        private Dictionary<PixelFormat, PixelFormat> formatTranslations = new Dictionary<PixelFormat, PixelFormat>();

        /// <summary>
        /// Format translations dictionary.
        /// </summary>
        public override Dictionary<PixelFormat, PixelFormat> FormatTranslations
        {
            get { return formatTranslations; }
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ResizeBicubic"/> class.
        /// </summary>
        /// 
        /// <param name="newWidth">Width of new image.</param>
        /// <param name="newHeight">Height of new image.</param>
        /// 
        public ResizeBicubic(int newWidth, int newHeight) :
            base(newWidth, newHeight)
        {
            formatTranslations[PixelFormat.Format8bppIndexed] = PixelFormat.Format8bppIndexed;
            formatTranslations[PixelFormat.Format24bppRgb] = PixelFormat.Format24bppRgb;
            formatTranslations[PixelFormat.Format32bppRgb] = PixelFormat.Format32bppRgb;
            formatTranslations[PixelFormat.Format32bppArgb] = PixelFormat.Format32bppArgb;
        }

        /// <summary>
        /// Process the filter on the specified image.
        /// </summary>
        /// 
        /// <param name="sourceData">Source image data.</param>
        /// <param name="destinationData">Destination image data.</param>
        /// 
        [MethodImpl(AggressiveOptimization)]
        protected override unsafe void ProcessFilter(UnmanagedImage sourceData, UnmanagedImage destinationData)
        {
            int channels = sourceData.PixelSize;

            if ((channels != 1) && (channels != 3) && (channels != 4))
                throw new InvalidOperationException("Execution should never reach here.");

            // get source image size
            int width = sourceData.Width;
            int height = sourceData.Height;

            int srcStride = sourceData.Stride;
            int dstStride = destinationData.Stride;
            double xFactor = (double)width / newWidth;
            double yFactor = (double)height / newHeight;

            byte* src = (byte*)sourceData.ImageData.ToPointer();
            byte* dst = (byte*)destinationData.ImageData.ToPointer();

            // width and height decreased by 1
            int ymax = height - 1;
            int xmax = width - 1;

            // X coordinates and coefficients are the same for all rows
            int[] columns = new int[newWidth];
            double[] columnWeights = new double[4 * newWidth];
            int[] scaledColumnWeights = new int[4 * newWidth];
            bool exactColumns = true;

            for (int x = 0; x < newWidth; x++)
            {
                double ox = (double)x * xFactor - 0.5;
                int ox1 = (int)ox;
                double dx = ox - (double)ox1;

                columns[x] = ox1;

                for (int m = 0; m < 4; m++)
                {
                    double weight = Interpolation.BiCubicKernel((double)(m - 1) - dx);
                    columnWeights[4 * x + m] = weight;
                    exactColumns &= ScaleWeight(weight, out scaledColumnWeights[4 * x + m]);
                }
            }

            // Each source row is resampled horizontally only once. The kernel covers four consecutive
            // rows, so row number modulo four gives every one of them its own slot.
            int samples = newWidth * channels;
            int[] resampledRows = new int[4 * samples];
            int* resampledRowNumbers = stackalloc int[4] { -1, -1, -1, -1 };

            double* rowWeights = stackalloc double[4];
            int* scaledRowWeights = stackalloc int[4];
            byte** srcRows = stackalloc byte*[4];
            int** rows = stackalloc int*[4];

            fixed (int* ox1 = columns, scaledKx = scaledColumnWeights, resampled = resampledRows)
            fixed (double* kx = columnWeights)
            {
                for (int y = 0; y < newHeight; y++, dst += dstStride)
                {
                    // Y coordinates
                    double oy = (double)y * yFactor - 0.5;
                    int oy1 = (int)oy;
                    double dy = oy - (double)oy1;
                    bool exact = exactColumns;

                    for (int n = 0; n < 4; n++)
                    {
                        rowWeights[n] = Interpolation.BiCubicKernel(dy - (double)(n - 1));
                        exact &= ScaleWeight(rowWeights[n], out scaledRowWeights[n]);

                        int oy2 = Math.Min(ymax, Math.Max(0, oy1 + n - 1));
                        int slot = oy2 & 3;
                        srcRows[n] = src + oy2 * srcStride;
                        rows[n] = resampled + slot * samples;

                        if (resampledRowNumbers[slot] != oy2)
                        {
                            ResampleRow(srcRows[n], rows[n], ox1, scaledKx, xmax, channels);
                            resampledRowNumbers[slot] = oy2;
                        }
                    }

                    long k0 = scaledRowWeights[0], k1 = scaledRowWeights[1], k2 = scaledRowWeights[2], k3 = scaledRowWeights[3];
                    int* r0 = rows[0], r1 = rows[1], r2 = rows[2], r3 = rows[3];

                    for (int i = 0; i < samples; i++)
                    {
                        long g = k0 * r0[i] + k1 * r1[i] + k2 * r2[i] + k3 * r3[i];

                        if (g < One / 2)
                        {
                            dst[i] = 0;
                            continue;
                        }

                        if (g >= 256 * One)
                        {
                            dst[i] = 255;
                            continue;
                        }

                        int value = (int)(g >> (2 * WeightBits));

                        if (((g + Tolerance) & (One - 1)) < 2 * Tolerance && !exact)
                        {
                            int x = i / channels;
                            value = SumWholeKernel(srcRows, rowWeights, ox1[x], kx + 4 * x, xmax, channels, i - x * channels);
                        }

                        dst[i] = (byte)value;
                    }
                }
            }

            // only the pointers are used above, which does not stop the garbage collector from freeing the images
            GC.KeepAlive(sourceData);
            GC.KeepAlive(destinationData);
        }

        // The first images would be processed by unoptimized code otherwise. .NET Standard 2.0 has no name for it.
        private const MethodImplOptions AggressiveOptimization = (MethodImplOptions)512;

        // The output is defined by summing up all 16 products of the kernel in floating point and cutting
        // off the fraction. The scaled integer sum differs from that by less than 0.0004 and gives the
        // same byte unless it is that close to an integer. Only those samples need the original sum.
        private const int WeightBits = 22;
        private const long One = 1L << (2 * WeightBits);
        private const long Tolerance = One >> 11;

        // Returns true if nothing is lost by scaling. This is the case when the image size is divided by
        // 2, 3 or 4 without remainder. The floating point sum is free of rounding errors then as well.
        private static bool ScaleWeight(double weight, out int scaledWeight)
        {
            double scaled = weight * (1 << WeightBits);
            scaledWeight = (int)Math.Round(scaled);
            return scaledWeight == scaled;
        }

        [MethodImpl(AggressiveOptimization)]
        private unsafe void ResampleRow(byte* src, int* dst, int* ox1, int* kx, int xmax, int channels)
        {
            // samples outside of the image repeat the first or last pixel
            int start = 0;
            int stop = newWidth;

            while ((start < stop) && (ox1[start] < 1))
            {
                ResampleEdge(src, dst + start * channels, ox1[start], kx + 4 * start, xmax, channels);
                start++;
            }

            while ((stop > start) && (ox1[stop - 1] + 2 > xmax))
            {
                stop--;
                ResampleEdge(src, dst + stop * channels, ox1[stop], kx + 4 * stop, xmax, channels);
            }

            kx += 4 * start;

            if (channels == 1)
            {
                for (int x = start; x < stop; x++, kx += 4)
                {
                    byte* p = src + ox1[x];
                    dst[x] = kx[0] * p[-1] + kx[1] * p[0] + kx[2] * p[1] + kx[3] * p[2];
                }

                return;
            }

            for (int x = start; x < stop; x++, kx += 4)
            {
                byte* p = src + ox1[x] * channels;

                for (int c = 0; c < channels; c++, p++)
                    dst[x * channels + c] = kx[0] * p[-channels] + kx[1] * p[0] + kx[2] * p[channels] + kx[3] * p[2 * channels];
            }
        }

        private static unsafe void ResampleEdge(byte* src, int* dst, int ox1, int* kx, int xmax, int channels)
        {
            for (int c = 0; c < channels; c++)
            {
                dst[c] = 0;

                for (int m = 0; m < 4; m++)
                    dst[c] += kx[m] * src[Math.Min(xmax, Math.Max(0, ox1 + m - 1)) * channels + c];
            }
        }

        private static unsafe int SumWholeKernel(byte** srcRows, double* rowWeights, int ox1, double* kx, int xmax, int channels, int channel)
        {
            double g = 0;

            for (int n = 0; n < 4; n++)
            {
                for (int m = 0; m < 4; m++)
                {
                    int ox2 = Math.Min(xmax, Math.Max(0, ox1 + m - 1));
                    g += rowWeights[n] * kx[m] * srcRows[n][ox2 * channels + channel];
                }
            }

            return (byte)Math.Max(0, Math.Min(255, g));
        }
    }
}