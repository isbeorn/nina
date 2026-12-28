// AForge Image Processing Library
// AForge.NET framework
// http://www.aforgenet.com/framework/
//
// Copyright © AForge.NET, 2005-2011
// contacts@aforgenet.com
//

namespace Accord.Imaging.Filters
{
    using System;
    using System.Collections.Generic;
    using System.Drawing;
    using System.Drawing.Imaging;

    /// <summary>
    /// Convolution filter.
    /// </summary>
    /// 
    /// <remarks><para>The filter implements convolution operator, which calculates each pixel
    /// of the result image as weighted sum of the correspond pixel and its neighbors in the source
    /// image. The weights are set by <see cref="Kernel">convolution kernel</see>. The weighted
    /// sum is divided by <see cref="Divisor"/> before putting it into result image and also
    /// may be thresholded using <see cref="Threshold"/> value.</para>
    /// 
    /// <para>Convolution is a simple mathematical operation which is fundamental to many common
    /// image processing filters. Depending on the type of provided kernel, the filter may produce
    /// different results, like blur image, sharpen it, find edges, etc.</para>
    /// 
    /// <para>The filter accepts 8 and 16 bpp grayscale images and 24, 32, 48 and 64 bpp
    /// color images for processing. Note: depending on the value of <see cref="ProcessAlpha"/>
    /// property, the alpha channel is either copied as is or processed with the kernel.</para>
    /// 
    /// <para>Sample usage:</para>
    /// <code>
    /// // define emboss kernel
    /// int[,] kernel = {
    ///             { -2, -1,  0 },
    ///             { -1,  1,  1 },
    ///             {  0,  1,  2 } };
    /// // create filter
    /// Convolution filter = new Convolution( kernel );
    /// // apply the filter
    /// filter.ApplyInPlace( image );
    /// </code>
    /// 
    /// <para><b>Initial image:</b></para>
    /// <img src="..\images\imaging\sample5.jpg" width="480" height="361" />
    /// <para><b>Result image:</b></para>
    /// <img src="..\images\imaging\emboss.jpg" width="480" height="361" />
    /// </remarks>
    /// 
    public class Convolution : BaseUsingCopyPartialFilter
    {
        // convolution kernel
        private int[,] kernel;
        // division factor
        private int divisor = 1;
        // threshold to add to weighted sum
        private int threshold = 0;
        // kernel size
        private int size;
        // use dynamic divisor for edges
        private bool dynamicDivisorForEdges = true;
        // specifies if alpha channel must be processed or just copied
        private bool processAlpha = false;

        // private format translation dictionary
        private Dictionary<PixelFormat, PixelFormat> formatTranslations = new Dictionary<PixelFormat, PixelFormat>();

        /// <summary>
        /// Format translations dictionary.
        /// </summary>
        public override Dictionary<PixelFormat, PixelFormat> FormatTranslations
        {
            get { return formatTranslations; }
        }

        /// <summary>
        /// Convolution kernel.
        /// </summary>
        /// 
        /// <remarks>
        /// <para><note>Convolution kernel must be square and its width/height
        /// should be odd and should be in the [3, 99] range.</note></para>
        /// 
        /// <para><note>Setting convolution kernel through this property does not
        /// affect <see cref="Divisor"/> - it is not recalculated automatically.</note></para>
        /// </remarks>
        /// 
        /// <exception cref="ArgumentException">Invalid kernel size is specified.</exception>
        /// 
        public int[,] Kernel
        {
            get { return kernel; }
            set
            {
                int s = value.GetLength(0);

                // check kernel size
                if ((s != value.GetLength(1)) || (s < 3) || (s > 99) || (s % 2 == 0))
                    throw new ArgumentException("Invalid kernel size.");

                this.kernel = value;
                this.size = s;
            }
        }

        /// <summary>
        /// Division factor.
        /// </summary>
        /// 
        /// <remarks><para>The value is used to divide convolution - weighted sum
        /// of pixels is divided by this value.</para>
        /// 
        /// <para><note>The value may be calculated automatically in the case if constructor
        /// with one parameter is used (<see cref="Convolution( int[,] )"/>).</note></para>
        /// </remarks>
        /// 
        /// <exception cref="ArgumentException">Divisor can not be equal to zero.</exception>
        /// 
        public int Divisor
        {
            get { return divisor; }
            set
            {
                if (value == 0)
                    throw new ArgumentException("Divisor can not be equal to zero.");
                divisor = value;
            }
        }

        /// <summary>
        /// Threshold to add to weighted sum.
        /// </summary>
        /// 
        /// <remarks><para>The property specifies threshold value, which is added to each weighted
        /// sum of pixels. The value is added right after division was done by <see cref="Divisor"/>
        /// value.</para>
        /// 
        /// <para>Default value is set to <b>0</b>.</para>
        /// </remarks>
        /// 
        public int Threshold
        {
            get { return threshold; }
            set { threshold = value; }
        }

        /// <summary>
        /// Use dynamic divisor for edges or not.
        /// </summary>
        /// 
        /// <remarks><para>The property specifies how to handle edges. If it is set to
        /// <see langword="false"/>, then the same divisor (which is specified by <see cref="Divisor"/>
        /// property or calculated automatically) will be applied both for non-edge regions
        /// and for edge regions. If the value is set to <see langword="true"/>, then dynamically
        /// calculated divisor will be used for edge regions, which is sum of those kernel
        /// elements, which are taken into account for particular processed pixel
        /// (elements, which are not outside image).</para>
        /// 
        /// <para>Default value is set to <see langword="true"/>.</para>
        /// </remarks>
        /// 
        public bool DynamicDivisorForEdges
        {
            get { return dynamicDivisorForEdges; }
            set { dynamicDivisorForEdges = value; }
        }

        /// <summary>
        /// Specifies if alpha channel must be processed or just copied.
        /// </summary>
        /// 
        /// <remarks><para>The property specifies the way how alpha channel is handled for 32 bpp
        /// and 64 bpp images. If the property is set to <see langword="false"/>, then alpha
        /// channel's values are just copied as is. If the property is set to <see langword="true"/>
        /// then alpha channel is convolved using the specified kernel same way as RGB channels.</para>
        /// 
        /// <para>Default value is set to <see langword="false"/>.</para>
        /// </remarks>
        /// 
        public bool ProcessAlpha
        {
            get { return processAlpha; }
            set { processAlpha = value; }
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Convolution"/> class.
        /// </summary>
        protected Convolution()
        {
            formatTranslations[PixelFormat.Format8bppIndexed] = PixelFormat.Format8bppIndexed;
            formatTranslations[PixelFormat.Format16bppGrayScale] = PixelFormat.Format16bppGrayScale;
            formatTranslations[PixelFormat.Format24bppRgb] = PixelFormat.Format24bppRgb;
            formatTranslations[PixelFormat.Format32bppRgb] = PixelFormat.Format32bppRgb;
            formatTranslations[PixelFormat.Format32bppArgb] = PixelFormat.Format32bppArgb;
            formatTranslations[PixelFormat.Format48bppRgb] = PixelFormat.Format48bppRgb;
            formatTranslations[PixelFormat.Format64bppArgb] = PixelFormat.Format64bppArgb;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Convolution"/> class.
        /// </summary>
        /// 
        /// <param name="kernel">Convolution kernel.</param>
        /// 
        /// <remarks><para>Using this constructor (specifying only convolution kernel),
        /// <see cref="Divisor">division factor</see> will be calculated automatically
        /// summing all kernel values. In the case if kernel's sum equals to zero,
        /// division factor will be assigned to 1.</para></remarks>
        /// 
        /// <exception cref="ArgumentException">Invalid kernel size is specified. Kernel must be
        /// square, its width/height should be odd and should be in the [3, 25] range.</exception>
        /// 
        public Convolution(int[,] kernel)
            : this()
        {
            Kernel = kernel;

            divisor = 0;

            // calculate divisor
            for (int i = 0, n = kernel.GetLength(0); i < n; i++)
            {
                for (int j = 0, k = kernel.GetLength(1); j < k; j++)
                {
                    divisor += kernel[i, j];
                }
            }
            if (divisor == 0)
                divisor = 1;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Convolution"/> class.
        /// </summary>
        /// 
        /// <param name="kernel">Convolution kernel.</param>
        /// <param name="divisor">Divisor, used used to divide weighted sum.</param>
        /// 
        /// <exception cref="ArgumentException">Invalid kernel size is specified. Kernel must be
        /// square, its width/height should be odd and should be in the [3, 25] range.</exception>
        /// <exception cref="ArgumentException">Divisor can not be equal to zero.</exception>
        /// 
        public Convolution(int[,] kernel, int divisor)
            : this()
        {
            Kernel = kernel;
            Divisor = divisor;
        }

        /// <summary>
        /// Process the filter on the specified image.
        /// </summary>
        /// 
        /// <param name="sourceData">Source image data.</param>
        /// <param name="destinationData">Destination image data.</param>
        /// <param name="rect">Image rectangle for processing by the filter.</param>
        /// 
        protected override unsafe void ProcessFilter(UnmanagedImage sourceData, UnmanagedImage destinationData, Rectangle rect)
        {
            int channels = Image.GetPixelFormatSize(sourceData.PixelFormat) / 8;

            // check pixel size to find if we deal with 8 or 16 bpp channels
            if ((channels <= 4) && (channels != 2))
            {
                ProcessImage((byte*)sourceData.ImageData.ToPointer(), (byte*)destinationData.ImageData.ToPointer(),
                    sourceData.Stride, destinationData.Stride, channels, rect);
            }
            else
            {
                ProcessImage((ushort*)sourceData.ImageData.ToPointer(), (ushort*)destinationData.ImageData.ToPointer(),
                    sourceData.Stride / 2, destinationData.Stride / 2, channels / 2, rect);
            }

            // only the pointers are used above, which does not stop the garbage collector from freeing the images
            GC.KeepAlive(sourceData);
            GC.KeepAlive(destinationData);
        }

        // Collects the kernel elements, which are not zero, together with the offsets of their samples. This is
        // for pixels, which are not on the edge. Returns false if there are none.
        private bool TryGetInnerKernel(Rectangle inner, int srcStride, int channels, out int[] weights, out int[] offsets)
        {
            int radius = size >> 1;
            int count = 0;

            weights = new int[size * size];
            offsets = new int[size * size];

            for (int i = 0; i < size; i++)
            {
                for (int j = 0; j < size; j++)
                {
                    if (kernel[i, j] == 0)
                        continue;

                    weights[count] = kernel[i, j];
                    offsets[count] = (i - radius) * srcStride + (j - radius) * channels;
                    count++;
                }
            }

            Array.Resize(ref weights, count);
            Array.Resize(ref offsets, count);

            return (inner.Width > 0) && (inner.Height > 0);
        }

        // Process images with 8 bits per channel
        private unsafe void ProcessImage(byte* src, byte* dst, int srcStride, int dstStride, int channels, Rectangle rect)
        {
            int radius = size >> 1;
            Rectangle inner = Rectangle.FromLTRB(rect.Left + radius, rect.Top + radius, rect.Right - radius, rect.Bottom - radius);
            bool processInner = TryGetInnerKernel(inner, srcStride, channels, out int[] weights, out int[] offsets);

            for (int y = rect.Top; y < rect.Bottom; y++)
            {
                byte* srcRow = src + y * srcStride;
                byte* dstRow = dst + y * dstStride;
                bool isInnerRow = processInner && (y >= inner.Top) && (y < inner.Bottom);

                for (int x = rect.Left; x < rect.Right; x++)
                {
                    if (isInnerRow && (x == inner.Left))
                    {
                        ProcessInnerPixels(srcRow + x * channels, dstRow + x * channels, inner.Width * channels, channels, weights, offsets);
                        x = inner.Right;
                    }

                    // kernel elements, which are inside of the rectangle
                    int firstRow = Math.Max(-radius, rect.Top - y);
                    int lastRow = Math.Min(radius, rect.Bottom - 1 - y);
                    int firstColumn = Math.Max(-radius, rect.Left - x);
                    int lastColumn = Math.Min(radius, rect.Right - 1 - x);
                    bool isEdge = (lastRow - firstRow + 1 < size) || (lastColumn - firstColumn + 1 < size);

                    for (int c = 0; c < channels; c++)
                    {
                        byte* p = srcRow + x * channels + c;

                        if ((c == RGB.A) && !processAlpha)
                        {
                            dstRow[x * channels + c] = *p;
                            continue;
                        }

                        long sum = 0;
                        long div = 0;

                        for (int i = firstRow; i <= lastRow; i++)
                        {
                            for (int j = firstColumn; j <= lastColumn; j++)
                            {
                                int k = kernel[i + radius, j + radius];

                                div += k;
                                sum += k * p[i * srcStride + j * channels];
                            }
                        }

                        if (!isEdge || !dynamicDivisorForEdges)
                            div = divisor;

                        if (div != 0)
                            sum /= div;

                        dstRow[x * channels + c] = (byte)Math.Max(0, Math.Min(byte.MaxValue, sum + threshold));
                    }
                }
            }
        }

        private unsafe void ProcessInnerPixels(byte* src, byte* dst, int samples, int channels, int[] weights, int[] offsets)
        {
            int count = weights.Length;
            bool copyAlpha = (channels == 4) && !processAlpha;

            fixed (int* w = weights, o = offsets)
            {
                for (int s = 0; s < samples; s++, src++, dst++)
                {
                    if (copyAlpha && ((s & 3) == RGB.A))
                    {
                        *dst = *src;
                        continue;
                    }

                    long sum = 0;

                    for (int i = 0; i < count; i++)
                        sum += w[i] * src[o[i]];

                    if (divisor != 1)
                        sum = Divide(sum);

                    *dst = (byte)Math.Max(0, Math.Min(byte.MaxValue, sum + threshold));
                }
            }
        }

        // Dividing integers is much faster than dividing long values on older processors. The
        // divisor -1 is left out, because the lowest integer has no positive counterpart.
        private long Divide(long sum)
        {
            return ((sum == (int)sum) && (divisor != -1)) ? (int)sum / divisor : sum / divisor;
        }

        // Process images with 16 bits per channel
        private unsafe void ProcessImage(ushort* src, ushort* dst, int srcStride, int dstStride, int channels, Rectangle rect)
        {
            int radius = size >> 1;
            Rectangle inner = Rectangle.FromLTRB(rect.Left + radius, rect.Top + radius, rect.Right - radius, rect.Bottom - radius);
            bool processInner = TryGetInnerKernel(inner, srcStride, channels, out int[] weights, out int[] offsets);

            for (int y = rect.Top; y < rect.Bottom; y++)
            {
                ushort* srcRow = src + y * srcStride;
                ushort* dstRow = dst + y * dstStride;
                bool isInnerRow = processInner && (y >= inner.Top) && (y < inner.Bottom);

                for (int x = rect.Left; x < rect.Right; x++)
                {
                    if (isInnerRow && (x == inner.Left))
                    {
                        ProcessInnerPixels(srcRow + x * channels, dstRow + x * channels, inner.Width * channels, channels, weights, offsets);
                        x = inner.Right;
                    }

                    // kernel elements, which are inside of the rectangle
                    int firstRow = Math.Max(-radius, rect.Top - y);
                    int lastRow = Math.Min(radius, rect.Bottom - 1 - y);
                    int firstColumn = Math.Max(-radius, rect.Left - x);
                    int lastColumn = Math.Min(radius, rect.Right - 1 - x);
                    bool isEdge = (lastRow - firstRow + 1 < size) || (lastColumn - firstColumn + 1 < size);

                    for (int c = 0; c < channels; c++)
                    {
                        ushort* p = srcRow + x * channels + c;

                        if ((c == RGB.A) && !processAlpha)
                        {
                            dstRow[x * channels + c] = *p;
                            continue;
                        }

                        long sum = 0;
                        long div = 0;

                        for (int i = firstRow; i <= lastRow; i++)
                        {
                            for (int j = firstColumn; j <= lastColumn; j++)
                            {
                                int k = kernel[i + radius, j + radius];

                                div += k;
                                sum += k * p[i * srcStride + j * channels];
                            }
                        }

                        if (!isEdge || !dynamicDivisorForEdges)
                            div = divisor;

                        if (div != 0)
                            sum /= div;

                        dstRow[x * channels + c] = (ushort)Math.Max(0, Math.Min(ushort.MaxValue, sum + threshold));
                    }
                }
            }
        }

        private unsafe void ProcessInnerPixels(ushort* src, ushort* dst, int samples, int channels, int[] weights, int[] offsets)
        {
            int count = weights.Length;
            bool copyAlpha = (channels == 4) && !processAlpha;

            fixed (int* w = weights, o = offsets)
            {
                for (int s = 0; s < samples; s++, src++, dst++)
                {
                    if (copyAlpha && ((s & 3) == RGB.A))
                    {
                        *dst = *src;
                        continue;
                    }

                    long sum = 0;

                    for (int i = 0; i < count; i++)
                        sum += w[i] * src[o[i]];

                    if (divisor != 1)
                        sum = Divide(sum);

                    *dst = (ushort)Math.Max(0, Math.Min(ushort.MaxValue, sum + threshold));
                }
            }
        }
    }
}
