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
using System;
using System.Drawing;

namespace NINA.Image.ImageAnalysis {

    public class ColorRemappingGeneral : ColorRemapping {

        // color maps
        private ushort[] redMap;

        private ushort[] greenMap;
        private ushort[] blueMap;
        private ushort[] grayMap;

        public ushort[] RedMap16 {
            get => redMap;
            set {
                // check the map
                if ((value == null) || (value.Length != 65536))
                    throw new ArgumentException("A map should be array with 65536 value.");

                redMap = value;
            }
        }

        public ushort[] GreenMap16 {
            get => greenMap;
            set {
                // check the map
                if ((value == null) || (value.Length != 65536))
                    throw new ArgumentException("A map should be array with 65536 value.");

                greenMap = value;
            }
        }

        public ushort[] BlueMap16 {
            get => blueMap;
            set {
                // check the map
                if ((value == null) || (value.Length != 65536))
                    throw new ArgumentException("A map should be array with 65536 value.");

                blueMap = value;
            }
        }

        public ushort[] GrayMap16 {
            get => grayMap;
            set {
                // check the map
                if ((value == null) || (value.Length != 65536))
                    throw new ArgumentException("A map should be array with 65536 value.");

                grayMap = value;
            }
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ColorRemapping"/> class.
        /// </summary>
        ///
        /// <remarks>Initializes the filter without any remapping. All
        /// pixel values are mapped to the same values.</remarks>
        ///
        public ColorRemappingGeneral(ushort[] redMap, ushort[] greenMap, ushort[] blueMap) {
            FormatTranslations[System.Drawing.Imaging.PixelFormat.Format48bppRgb] = System.Drawing.Imaging.PixelFormat.Format48bppRgb;
            RedMap16 = redMap;
            GreenMap16 = greenMap;
            BlueMap16 = blueMap;
        }

        public ColorRemappingGeneral(ushort[] grayMap) {
            FormatTranslations[System.Drawing.Imaging.PixelFormat.Format16bppGrayScale] = System.Drawing.Imaging.PixelFormat.Format16bppGrayScale;
            GrayMap16 = grayMap;
        }

        /// <summary>
        /// Process the filter on the specified image.
        /// </summary>
        ///
        /// <param name="image">Source image data.</param>
        /// <param name="rect">Image rectangle for processing by the filter.</param>
        ///
        protected override unsafe void ProcessFilter(UnmanagedImage image, Rectangle rect) {
            // processing start and stop X,Y positions
            int startX = rect.Left;
            int startY = rect.Top;
            int stopX = rect.Right;
            int stopY = rect.Bottom;

            // do the job
            byte* scan0 = (byte*)image.ImageData.ToPointer();

            if (image.PixelFormat == System.Drawing.Imaging.PixelFormat.Format16bppGrayScale) {
                // grayscale image
                // the maps always have an entry for each ushort value, see the setters
                fixed (ushort* gray = grayMap) {
                    for (int y = startY; y < stopY; y++) {
                        // rows are padded to a multiple of 4 bytes
                        ushort* ptr = (ushort*)(scan0 + ((long)y * image.Stride)) + startX;

                        for (int x = startX; x < stopX; x++, ptr++) {
                            *ptr = gray[*ptr];
                        }
                    }
                }
            } else {
                // RGB image
                fixed (ushort* red = redMap, green = greenMap, blue = blueMap) {
                    for (int y = startY; y < stopY; y++) {
                        ushort* ptr = (ushort*)(scan0 + ((long)y * image.Stride)) + (startX * 3);

                        for (int x = startX; x < stopX; x++, ptr += 3) {
                            ptr[RGB.R] = red[ptr[RGB.R]];
                            ptr[RGB.G] = green[ptr[RGB.G]];
                            ptr[RGB.B] = blue[ptr[RGB.B]];
                        }
                    }
                }
            }
        }
    }
}