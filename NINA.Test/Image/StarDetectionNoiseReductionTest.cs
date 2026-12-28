#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using NINA.Core.Enum;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Test.Image {

    [TestFixture]
    public class StarDetectionNoiseReductionTest {
        private const int StarColumns = 5;
        private const int StarRows = 4;
        private const int Spacing = 80;

        /// <summary>
        /// Verifies every setting for frames that are too small to be downscaled. They used to skip the noise reduction
        /// and additionally lost the blur of the edge detection, so no star of this frame was found.
        /// </summary>
        [TestCase(NoiseReductionEnum.None)]
        [TestCase(NoiseReductionEnum.Median)]
        [TestCase(NoiseReductionEnum.Normal)]
        [TestCase(NoiseReductionEnum.High)]
        [TestCase(NoiseReductionEnum.Highest)]
        public async Task Detect_FindsOnlyTheStarsOfSmallNoisyFrame(NoiseReductionEnum noiseReduction) {
            var image = CreateNoisyStarField();
            var parameters = new StarDetectionParams { Sensitivity = StarSensitivityEnum.High, NoiseReduction = noiseReduction };

            var result = await new StarDetection().Detect(image, image.Image.Format, parameters, null, CancellationToken.None);

            int found = result.StarList.Count(star => IsCloseToStar(star.Position.X) && IsCloseToStar(star.Position.Y));
            found.Should().BeGreaterThan(StarColumns * StarRows / 2);
            result.StarList.Should().HaveCount(found, "everything else is noise");
        }

        private static bool IsCloseToStar(float position) {
            return Math.Abs((position % Spacing) - (Spacing / 2)) < 2;
        }

        private static IRenderedImage CreateNoisyStarField() {
            const int width = StarColumns * Spacing;
            const int height = StarRows * Spacing;
            const double sigma = 2.5;
            var random = new Random(1);
            var pixels = new ushort[width * height];

            for (int i = 0; i < pixels.Length; i++) {
                double x = (i % width % Spacing) - (Spacing / 2);
                double y = (i / width % Spacing) - (Spacing / 2);
                pixels[i] = (ushort)(10000 + random.Next(9000) + (20000 * Math.Exp(-((x * x) + (y * y)) / (2 * sigma * sigma))));
            }

            var factory = new ImageDataFactoryTestUtility().ImageDataFactory;
            return factory.CreateBaseImageData(pixels, width, height, bitDepth: 16, isBayered: false, new ImageMetaData()).RenderImage();
        }
    }
}