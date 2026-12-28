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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;

namespace NINA.Test.Image.ImageAnalysis {

    /// <summary>
    /// The expected values contain a hash of all values of all stars. They only change when the detection result changes.
    /// The eccentricity is rounded, as its last digits depend on the order of the summation.
    /// </summary>
    [TestFixture]
    public class StarDetectionBehaviorTest {
        private const int Height = 480;

        /// <summary>
        /// Wider images are resized before the detection
        /// </summary>
        private const int MaximumDetectionWidth = 1552;

        private readonly StarDetection detector = new();
        private IReadOnlyDictionary<int, IRenderedImage> images = null!;

        [OneTimeSetUp]
        public void SetUp() {
            images = new[] { MaximumDetectionWidth, 1801 }.ToDictionary(width => width, width => Render(CreateStarField(width), width));
        }

        [TestCase(MaximumDetectionWidth, StarSensitivityEnum.Normal, "74 detected, 74 listed, 0 brightest, HFR 2.671732, 23105AE88D556D28")]
        [TestCase(MaximumDetectionWidth, StarSensitivityEnum.Highest, "78 detected, 78 listed, 0 brightest, HFR 2.937897, 30ABA31CD8237E4F")]
        [TestCase(1801, StarSensitivityEnum.Normal, "76 detected, 76 listed, 0 brightest, HFR 2.967375, 880DC654301FACE2")]
        public async Task Detect_StarField_ProducesExactResult(int width, StarSensitivityEnum sensitivity, string expected) {
            var result = await Detect(width, new StarDetectionParams { Sensitivity = sensitivity });

            Summarize(result).Should().Be(expected);
        }

        [Test]
        public async Task Detect_RegionOfInterest_ProducesExactResult() {
            var result = await Detect(MaximumDetectionWidth, new StarDetectionParams { UseROI = true, InnerCropRatio = 0.3, OuterCropRatio = 0.8 });

            Summarize(result).Should().Be("41 detected, 41 listed, 0 brightest, HFR 2.646918, 21AA97211AD42796");
        }

        [Test]
        public async Task Detect_LimitedNumberOfAutoFocusStars_MatchesThemInTheNextExposure() {
            var first = await Detect(MaximumDetectionWidth, new StarDetectionParams { IsAutoFocus = true, NumberOfAFStars = 7 });
            var next = await Detect(1801, new StarDetectionParams { IsAutoFocus = true, NumberOfAFStars = 7, MatchStarPositions = first.BrightestStarPositions });

            new[] { Summarize(first), Summarize(next) }.Should().Equal(
                "74 detected, 7 listed, 7 brightest, HFR 5.206021, 8A7E1EE790F25839",
                "76 detected, 7 listed, 0 brightest, HFR 2.743479, B12FE82C1CBB4498");
        }

        /// <summary>
        /// The distance to the image border limits the radius of the measurement
        /// </summary>
        [TestCase(4, 200)]
        [TestCase(MaximumDetectionWidth - 5, 200)]
        [TestCase(500, 4)]
        [TestCase(500, Height - 5)]
        public async Task Detect_StarAtTheImageBorder_IsMeasuredUpToTheBorder(double centerX, double centerY) {
            var field = Enumerable.Repeat(1000d, MaximumDetectionWidth * Height).ToArray();
            AddStar(field, MaximumDetectionWidth, centerX, centerY, 2.6, 2.6, 0, 30000);
            var pixels = Array.ConvertAll(field, value => (ushort)value);

            var result = await detector.Detect(Render(pixels, MaximumDetectionWidth), PixelFormats.Gray16, new StarDetectionParams(), null, CancellationToken.None);

            var star = result.StarList.Should().ContainSingle().Subject;
            var box = star.BoundingBox;
            var region = System.Drawing.Rectangle.Intersect(
                new System.Drawing.Rectangle(box.X - box.Width, box.Y - box.Height, box.Width * 3, box.Height * 3),
                new System.Drawing.Rectangle(0, 0, MaximumDetectionWidth, Height));
            var expected = new StarDetection.Star {
                Position = new Accord.Point(box.X + ((box.Width - 1) / 2f), box.Y + ((box.Height - 1) / 2f)),
                Radius = box.Width,
                SurroundingMean = star.Background,
                MaxPixelValue = star.MaxBrightness
            };
            expected.Calculate(Enumerable.Range(0, region.Width * region.Height)
                .Select(index => (X: region.X + (index / region.Height), Y: region.Y + (index % region.Height)))
                .Select(point => new StarDetection.PixelData(point.X, point.Y, pixels[point.X + (point.Y * MaximumDetectionWidth)]))
                .ToList());
            (star.Position, star.HFR, star.FWHM, star.AverageBrightness).Should().Be((expected.Position, expected.HFR, expected.FWHM, expected.Average));
        }

        /// <summary>
        /// The resize factor is 194 / 195, so stars with a distance of 195 pixels look the same after the resize
        /// </summary>
        [TestCase(3, 2.6)]
        [TestCase(5, 1.5)]
        [TestCase(7, 2)]
        public async Task Detect_StarsOfTheSameSize_AreNotRejectedAsOutliers(int count, double sigma) {
            const int width = 1560;
            var field = Enumerable.Repeat(1000d, width * Height).ToArray();
            for (var star = 0; star < count; star++) {
                AddStar(field, width, 100 + (star * 195), 200, sigma, sigma, 0, 30000);
            }

            var image = Render(Array.ConvertAll(field, value => (ushort)value), width);
            var result = await detector.Detect(image, PixelFormats.Gray16, new StarDetectionParams(), null, CancellationToken.None);

            result.StarList.Should().HaveCount(count);
        }

        [TestCase(1000, 1, 1, 1)]
        [TestCase(MaximumDetectionWidth, 1, 1, 1)]
        [TestCase(1940, 0.8, 0.8, 0.8)]
        [TestCase(2328, 2 / 3d, 2 / 3d, 2 / 3d)]
        [TestCase(3104, 0.5, 0.5, 2 / 3d)]
        [TestCase(6208, 0.25, 0.5, 2 / 3d)]
        [TestCase(9700, 0.16, 0.5, 2 / 3d)]
        public void GetResizeFactor_IsNeverSmallerForAHigherSensitivity(int width, double normal, double high, double highest) {
            var sensitivities = new[] { StarSensitivityEnum.Normal, StarSensitivityEnum.High, StarSensitivityEnum.Highest };

            sensitivities.Select(sensitivity => StarDetection.GetResizeFactor(width, sensitivity, new ImageMetaData())).Should().Equal(normal, high, highest);
        }

        [TestCase(6208, 3.76, 800, 1, 1 / 2d)]
        [TestCase(6208, 3.76, 320, 1, 1 / 2d)]
        [TestCase(6208, 3.76, 300, 1, 2 / 3d)]
        [TestCase(6208, 3.76, 300, 0, 2 / 3d)]
        [TestCase(1940, 3.76, 320, 1, 0.8)]
        [TestCase(1940, 3.76, 300, 1, 0.8)]
        [TestCase(3104, 3.76, 540, 1, 1 / 2d)]
        [TestCase(3104, 3.76, 540, 2, 2 / 3d)]
        [TestCase(3104, 7.52, 540, 1, 2 / 3d)]
        [TestCase(6208, double.NaN, 300, 1, 1 / 2d)]
        [TestCase(6208, 3.76, double.NaN, 1, 1 / 2d)]
        [TestCase(6208, 0, 300, 1, 1 / 2d)]
        [TestCase(6208, 3.76, 0, 1, 1 / 2d)]
        [TestCase(6208, 0, 0, 1, 1 / 2d)]
        public void GetResizeFactor_HighSensitivity_IsLargerForWideFields(int width, double pixelSize, double focalLength, int binning, double expected) {
            var metaData = CreateMetaData(pixelSize, focalLength, binning);

            StarDetection.GetResizeFactor(width, StarSensitivityEnum.High, metaData).Should().Be(expected);
        }

        [Test]
        public async Task Detect_HighSensitivity_UsesTheScaleOfTheBinnedImage() {
            const int width = 3200;
            var pixels = CreateStarField(width);
            var parameters = new StarDetectionParams { Sensitivity = StarSensitivityEnum.High };

            var results = new List<string>();
            foreach (var metaData in new[] { CreateMetaData(3.76, 540, 1), CreateMetaData(3.76, 540, 2), CreateMetaData(7.52, 540, 1) }) {
                results.Add(Summarize(await detector.Detect(Render(pixels, width, metaData), PixelFormats.Gray16, parameters, null, CancellationToken.None)));
            }

            results[1].Should().Be(results[2]).And.NotBe(results[0]);
        }

        [Test]
        public async Task Detect_ConcurrentCalls_DoNotShareState() {
            var widths = Enumerable.Range(0, 6).Select(index => images.Keys.ElementAt(index % 2)).ToList();
            var expected = widths.Distinct().ToDictionary(width => width, width => Summarize(Detect(width, new StarDetectionParams()).Result));

            var results = await Task.WhenAll(widths.Select(width => Task.Run(() => Detect(width, new StarDetectionParams()))));

            results.Select(Summarize).Should().Equal(widths.Select(width => expected[width]));
        }

        private Task<StarDetectionResult> Detect(int width, StarDetectionParams parameters) {
            return detector.Detect(images[width], PixelFormats.Gray16, parameters, null, CancellationToken.None);
        }

        private static ImageMetaData CreateMetaData(double pixelSize, double focalLength, int binning) {
            return new ImageMetaData {
                Camera = { PixelSize = pixelSize, BinX = binning, BinY = binning },
                Telescope = { FocalLength = focalLength }
            };
        }

        private IRenderedImage Render(ushort[] pixels, int width, ImageMetaData? metaData = null) {
            return new BaseImageData(pixels, width, pixels.Length / width, 16, false, metaData ?? new ImageMetaData(), null!, detector, null!).RenderImage();
        }

        /// <summary>
        /// Noisy background with small, large, elongated, saturated, defocused and overlapping stars, also at the border
        /// </summary>
        private static ushort[] CreateStarField(int width) {
            var random = new Random(42);
            var field = new double[width * Height];
            for (var i = 0; i < field.Length; i++) {
                field[i] = 4000 + (random.NextDouble() * 400) + (i % width);
            }

            for (var star = 0; star < 110; star++) {
                var ring = star % 10 == 9 ? 4 + (random.NextDouble() * 14) : 0;
                var sigmaX = 1.1 + (Math.Pow(random.NextDouble(), 3) * 7);
                var sigmaY = star % 3 == 0 ? sigmaX * (0.6 + (random.NextDouble() * 0.8)) : sigmaX;
                var amplitude = 8000 + (random.NextDouble() * 90000);
                AddStar(field, width, random.NextDouble() * width, random.NextDouble() * Height, sigmaX, sigmaY, ring, amplitude);
            }

            return Array.ConvertAll(field, value => (ushort)Math.Min(ushort.MaxValue, value));
        }

        private static void AddStar(double[] field, int width, double centerX, double centerY, double sigmaX, double sigmaY, double ring, double amplitude) {
            for (var y = Math.Max(0, (int)centerY - 40); y < Math.Min(Height, centerY + 40); y++) {
                for (var x = Math.Max(0, (int)centerX - 40); x < Math.Min(width, centerX + 40); x++) {
                    var dx = x - centerX;
                    var dy = y - centerY;
                    if (ring > 0) {
                        var distance = Math.Sqrt((dx * dx) + (dy * dy)) - ring;
                        field[x + (y * width)] += amplitude / 3 * Math.Exp(-distance * distance / (2 * sigmaX * sigmaX));
                    } else {
                        field[x + (y * width)] += amplitude * Math.Exp(-(dx * dx / (2 * sigmaX * sigmaX)) - (dy * dy / (2 * sigmaY * sigmaY)));
                    }
                }
            }
        }

        private static string Summarize(StarDetectionResult result) {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(result.AverageHFR);
            writer.Write(result.AverageFWHM);
            writer.Write(Math.Round(result.AverageEccentricity, 10));
            writer.Write(result.HFRStdDev);
            foreach (var star in result.StarList) {
                writer.Write(star.HFR);
                writer.Write(star.FWHM);
                writer.Write(Math.Round(star.Eccentricity, 10));
                writer.Write(star.Position.X);
                writer.Write(star.Position.Y);
                writer.Write(star.AverageBrightness);
                writer.Write(star.MaxBrightness);
                writer.Write(star.Background);
                writer.Write(star.BoundingBox.X);
                writer.Write(star.BoundingBox.Y);
                writer.Write(star.BoundingBox.Width);
                writer.Write(star.BoundingBox.Height);
            }
            foreach (var position in result.BrightestStarPositions ?? new List<Accord.Point>()) {
                writer.Write(position.X);
                writer.Write(position.Y);
            }

            var hash = Convert.ToHexString(SHA256.HashData(stream.ToArray()))[..16];
            return string.Create(CultureInfo.InvariantCulture, $"{result.DetectedStars} detected, {result.StarList.Count} listed, {result.BrightestStarPositions?.Count ?? 0} brightest, HFR {result.AverageHFR:F6}, {hash}");
        }
    }
}
