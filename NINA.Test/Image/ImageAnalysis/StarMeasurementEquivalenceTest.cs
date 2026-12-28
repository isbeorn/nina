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
using NINA.Image.ImageAnalysis;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace NINA.Test.Image.ImageAnalysis {

    /// <summary>
    /// Compares the star measurements with a straightforward implementation of the same arithmetic
    /// </summary>
    [TestFixture]
    public class StarMeasurementEquivalenceTest {
        private const int Width = 160;
        private const int Height = 140;

        [Test]
        public void EstimateBackground_EqualsReference() {
            var random = new Random(1);
            for (var run = 0; run < 3000; run++) {
                var level = random.Next(ushort.MaxValue + 1);
                var spread = random.Next(3) switch { 0 => 3, 1 => 300, _ => 40000 };
                var outliers = random.NextDouble() * 0.6;
                var pixels = new ushort[random.Next(1, run % 100 == 0 ? 20000 : 300)];
                for (var i = 0; i < pixels.Length; i++) {
                    pixels[i] = random.NextDouble() < outliers
                        ? (ushort)random.Next(ushort.MaxValue + 1)
                        : (ushort)Math.Clamp(level + random.Next(-spread / 2, (spread / 2) + 1), 0, ushort.MaxValue);
                }

                EstimateBackground(pixels).Should().Be(Reference.EstimateBackground(pixels), $"run {run}");
            }
        }

        [Test]
        public void EstimateBackground_SmallRangeOfValues_EqualsReference() {
            var random = new Random(4);
            for (var run = 0; run < 6000; run++) {
                var pixels = new ushort[run % 100 == 0 ? random.Next(1, 20000) : run % 3 == 0 ? random.Next(1, 12) : random.Next(1, 700)];
                var step = random.Next(3) == 0 ? random.Next(2, 20) : 1;
                var spread = random.Next(Math.Max(1, 5 * pixels.Length / step));
                var level = random.Next(4) switch { 0 => 0, 1 => ushort.MaxValue - (spread * step), _ => random.Next(ushort.MaxValue + 1) };
                var outliers = random.Next(3) == 0 ? 0 : random.NextDouble() * 0.3;
                for (var i = 0; i < pixels.Length; i++) {
                    var value = random.NextDouble() < outliers
                        ? random.Next(spread + 1)
                        : (spread / 2) + random.Next(-spread / 20, (spread / 20) + 1);
                    pixels[i] = (ushort)Math.Clamp(level + (value * step), 0, ushort.MaxValue);
                }

                EstimateBackground(pixels).Should().Be(Reference.EstimateBackground(pixels), $"run {run}");
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(1000)]
        public void EstimateBackground_ConstantOrTwoValues_EqualsReference(int length) {
            foreach (ushort value in new ushort[] { 0, 1, 1000, 65534, 65535 }) {
                foreach (ushort other in new ushort[] { value, 0, 65535, (ushort)(value ^ 1), (ushort)(value ^ 64) }) {
                    foreach (var otherCount in new[] { 0, 1, length / 2, length - 1 }) {
                        var pixels = Enumerable.Range(0, length).Select(i => i < otherCount ? other : value).ToArray();
                        EstimateBackground(pixels).Should().Be(Reference.EstimateBackground(pixels), $"{otherCount} x {other}, {length - otherCount} x {value}");
                    }
                }
            }
        }

        [TestCase(new ushort[0])]
        [TestCase(new ushort[] { 7 })]
        [TestCase(new ushort[] { 0, 65535 })]
        [TestCase(new ushort[] { 65535, 65535, 65535, 65535 })]
        [TestCase(new ushort[] { 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 65535 })]
        [TestCase(new ushort[] { 1, 2, 2, 2, 3, 3, 3, 300, 301, 20000 })]
        public void EstimateBackground_SpecialCases_EqualReference(ushort[] pixels) {
            EstimateBackground(pixels).Should().Be(Reference.EstimateBackground(pixels));
        }

        [Test]
        public void StandsOutFromBackground_EqualsReference() {
            var random = new Random(5);
            var valueCounts = new int[ushort.MaxValue + 1];
            var accepted = 0;
            const int runs = 20000;
            for (var run = 0; run < runs; run++) {
                var (image, box, region, createStar) = CreateCandidate(random);
                var minimumNumberOfPixels = random.Next(1, 8);
                var expected = createStar();
                var standsOut = Reference.StandsOutFromBackground(expected, ToPixelData(image, region), minimumNumberOfPixels);

                var star = createStar();
                StarDetection.StandsOutFromBackground(star, image, Width, region, minimumNumberOfPixels, valueCounts).Should().Be(standsOut, $"run {run}, {box} in {region}");
                if (standsOut) {
                    accepted++;
                    (star.MeanBrightness, star.SurroundingMean, star.MaxPixelValue).Should().Be((expected.MeanBrightness, expected.SurroundingMean, expected.MaxPixelValue), $"run {run}");
                }
            }

            accepted.Should().BeInRange(runs / 5, runs * 4 / 5);
        }

        [TestCase(35, false, Description = "2.4 sigma, as noise in debayered images")]
        [TestCase(60, true, Description = "4 sigma")]
        public void StandsOutFromBackground_OnlyAcceptsPixelsClearlyAboveTheNoise(int brightness, bool expected) {
            var box = new Rectangle(20, 20, 8, 8);
            var region = new Rectangle(12, 12, 24, 24);
            var image = new ushort[Width * Height];
            for (var i = 0; i < image.Length; i++) {
                var x = i % Width;
                var y = i / Width;
                var noise = (x + y) % 2 == 0 ? 10 : -10;
                image[i] = (ushort)(1000 + (box.Contains(x, y) ? brightness : noise));
            }

            var star = new StarDetection.Star { Position = new Accord.Point(24, 24), Radius = 4, Rectangle = box };

            StarDetection.StandsOutFromBackground(star, image, Width, region, 7, new int[ushort.MaxValue + 1]).Should().Be(expected);
        }

        [Test]
        public void Calculate_ImageRegion_EqualsPixelListAndReference() {
            var random = new Random(2);
            for (var run = 0; run < 400; run++) {
                var (image, region, createStar) = CreateScene(random, run);
                var pixels = ToPixelData(image, region);
                var expected = createStar();
                Reference.Calculate(expected, pixels, out var measurements);

                var fromList = createStar();
                fromList.Calculate(pixels);
                Describe(fromList).Should().Be(Describe(expected.Position, measurements), $"run {run}");

                var fromRegion = createStar();
                fromRegion.Calculate(image, Width, region);
                Describe(fromRegion).Should().Be(Describe(fromList), $"run {run}");
            }
        }

        [Test]
        public void Calculate_FractionalPixelValues_OnlyDiffersInTheRoundingOfTheHfr() {
            var random = new Random(3);
            for (var run = 0; run < 200; run++) {
                var (image, region, createStar) = CreateScene(random, run);
                var pixels = ToPixelData(image, region).Select(pixel => pixel with { Value = pixel.Value + random.NextDouble() }).ToList();
                var expected = createStar();
                Reference.Calculate(expected, pixels, out var measurements);

                var star = createStar();
                star.Calculate(pixels);

                if (double.IsNaN(measurements.HFR)) {
                    star.HFR.Should().Be(double.NaN, $"run {run}");
                } else {
                    star.HFR.Should().BeApproximately(measurements.HFR, 1e-10, $"run {run}");
                }

                Describe(star).Should().Be(Describe(expected.Position, measurements with { HFR = star.HFR }), $"run {run}");
            }
        }

        [Test]
        public void Calculate_RepeatedCoordinates_EqualsReference() {
            StarDetection.Star CreateStar() => new() { Position = new Accord.Point(2f, 2f), Radius = 2d, SurroundingMean = 100d, MaxPixelValue = 1000d };
            var pixels = new List<StarDetection.PixelData>();
            for (var repetition = 0; repetition < 9; repetition++) {
                for (var i = 0; i < 25; i++) {
                    pixels.Add(new StarDetection.PixelData(i / 5, i % 5, 100 + (i * 37 % 11 * 90) + repetition));
                }
            }

            var expected = CreateStar();
            Reference.Calculate(expected, pixels, out var measurements);

            var star = CreateStar();
            star.Calculate(pixels);

            Describe(star).Should().Be(Describe(expected.Position, measurements));
        }

        [Test]
        public void Calculate_WithoutPixels_ResetsMeasurements() {
            var star = new StarDetection.Star { Position = new Accord.Point(2f, 2f), Radius = 2d, MaxPixelValue = 10 };
            star.Calculate(ToPixelData(Enumerable.Repeat((ushort)5, Width * Height).ToArray(), new Rectangle(0, 0, 5, 5)));
            star.HFR.Should().BePositive();

            star.Calculate(new List<StarDetection.PixelData>());

            Describe(star).Should().Be(Describe(star.Position, new Measurements(double.NaN, double.NaN, double.NaN, double.NaN)));
        }

        /// <summary>
        /// Without memory for the counts the pixels are always sorted
        /// </summary>
        private static (double, double) EstimateBackground(ushort[] pixels) {
            var counts = Enumerable.Repeat(-1, ushort.MaxValue + 1).ToArray();
            var background = StarDetection.EstimateBackground(pixels.ToArray(), new ushort[pixels.Length], counts);
            var sortedBackground = StarDetection.EstimateBackground(pixels.ToArray(), new ushort[pixels.Length], default);

            sortedBackground.Should().Be(background);
            return background;
        }

        /// <summary>
        /// A box with a faint spot or only noise. The region around it can be cut off at the image border.
        /// </summary>
        private static (ushort[] Image, Rectangle Box, Rectangle Region, Func<StarDetection.Star> CreateStar) CreateCandidate(Random random) {
            var box = new Rectangle(random.Next(Width - 16), random.Next(Height - 16), random.Next(2, 17), random.Next(2, 17));
            var region = Rectangle.Intersect(new Rectangle(box.X - box.Width, box.Y - box.Height, box.Width * 3, box.Height * 3), new Rectangle(0, 0, Width, Height));
            var position = new Accord.Point(box.X + (box.Width / 2f) + (random.Next(-2, 3) / 2f), box.Y + (box.Height / 2f) + (random.Next(-2, 3) / 2f));
            var radius = random.Next(1, Math.Max(box.Width, box.Height) + 1) / 2d;
            var background = random.Next(3) == 0 ? random.Next(200) : random.Next(200, 50000);
            var noise = random.Next(1, 300);
            var amplitude = random.Next(4) == 0 ? 0 : random.Next(4 * noise);
            var spot = random.NextDouble() * radius;
            var image = new ushort[Width * Height];
            for (var x = region.Left; x < region.Right; x++) {
                for (var y = region.Top; y < region.Bottom; y++) {
                    var inSpot = Math.Pow(x - position.X, 2) + Math.Pow(y - position.Y, 2) <= spot * spot;
                    image[x + (Width * y)] = (ushort)(background + random.Next(noise) + (inSpot ? amplitude : 0));
                }
            }

            return (image, box, region, () => new StarDetection.Star { Position = position, Radius = radius, Rectangle = box });
        }

        /// <summary>
        /// A round, elongated, saturated or defocused star on noise. The region can be cut off at the image border.
        /// </summary>
        private static (ushort[] Image, Rectangle Region, Func<StarDetection.Star> CreateStar) CreateScene(Random random, int run) {
            var centerX = random.Next(Width) + (run % 3 == 0 ? 0 : random.NextDouble());
            var centerY = random.Next(Height) + (run % 3 == 0 ? 0 : random.NextDouble());
            var radius = 1 + (random.NextDouble() * (run % 10 == 0 ? 60 : 9));
            var ring = run % 4 == 0 ? radius * 0.6 : 0;
            var sigmaX = Math.Max(0.6, radius / 3);
            var sigmaY = sigmaX * (0.7 + (random.NextDouble() * 0.6));
            var background = random.Next(100, 30000);
            var amplitude = random.Next(50, 90000);
            var image = new ushort[Width * Height];
            for (var i = 0; i < image.Length; i++) {
                var dx = (i % Width) - centerX;
                var dy = (i / Width) - centerY;
                var distance = Math.Sqrt((dx * dx / (sigmaX * sigmaX)) + (dy * dy / (sigmaY * sigmaY))) - (ring / sigmaX);
                image[i] = (ushort)Math.Min(ushort.MaxValue, background + random.Next(run % 5 == 0 ? 1 : 200) + (amplitude * Math.Exp(-0.5 * distance * distance)));
            }

            var size = (int)Math.Ceiling(3 * radius);
            var region = Rectangle.Intersect(new Rectangle((int)centerX - size, (int)centerY - size, (2 * size) + 1, (2 * size) + 1), new Rectangle(0, 0, Width, Height));
            var position = new Accord.Point((float)(centerX + (random.NextDouble() * 2) - 1), (float)(centerY + (random.NextDouble() * 2) - 1));
            var surroundingMean = background + (random.Next(400) / 2d) - 50;
            return (image, region, () => new StarDetection.Star { Position = position, Radius = radius, SurroundingMean = surroundingMean, MaxPixelValue = image.Max() });
        }

        private static List<StarDetection.PixelData> ToPixelData(ushort[] image, Rectangle region) {
            var pixels = new List<StarDetection.PixelData>();
            for (var x = region.Left; x < region.Right; x++) {
                for (var y = region.Top; y < region.Bottom; y++) {
                    pixels.Add(new StarDetection.PixelData(x, y, image[x + (Width * y)]));
                }
            }

            return pixels;
        }

        private static string Describe(StarDetection.Star star) {
            return Describe(star.Position, new Measurements(star.HFR, star.FWHM, star.Eccentricity, star.Average));
        }

        private static string Describe(Accord.Point position, Measurements measurements) {
            return $"{position.X:R} {position.Y:R} {measurements.HFR:R} {measurements.FWHM:R} {measurements.Eccentricity:R} {measurements.Average:R}";
        }

        private sealed record Measurements(double HFR, double FWHM, double Eccentricity, double Average);

        /// <summary>
        /// The implementation of version 3.3 with one object per pixel, without vector instructions. The brightness limit was 1.5 instead of 3 sigma.
        /// </summary>
        private static class Reference {

            public static (double Background, double Sigma) EstimateBackground(ushort[] pixels) {
                var values = pixels.Select(pixel => (double)pixel).Order().ToList();
                if (values.Count == 0) {
                    return (0d, 0d);
                }

                for (var iteration = 0; iteration < 3 && values.Count > 1; iteration++) {
                    var median = Median(values);
                    var mad = Median(values.Select(value => Math.Abs(value - median)).Order().ToList());
                    var sigma = mad > 0 ? 1.4826d * mad : StandardDeviation(values, median);
                    if (sigma <= 0) {
                        return (median, 0d);
                    }

                    var clipped = values.Where(value => Math.Abs(value - median) <= 3d * sigma).ToList();
                    if (clipped.Count == values.Count || clipped.Count == 0) {
                        return (median, sigma);
                    }

                    values = clipped;
                }

                return (Median(values), StandardDeviation(values, Median(values)));
            }

            public static bool StandsOutFromBackground(StarDetection.Star star, List<StarDetection.PixelData> pixels, int minimumNumberOfPixels) {
                var starPixels = pixels
                    .Where(pixel => star.Rectangle.Contains(pixel.PosX, pixel.PosY))
                    .Where(pixel => Square(pixel.PosX - (double)star.Position.X) + Square(pixel.PosY - (double)star.Position.Y) <= Square(star.Radius))
                    .Select(pixel => pixel.Value)
                    .ToList();
                var backgroundPixels = pixels
                    .Where(pixel => !star.Rectangle.Contains(pixel.PosX, pixel.PosY))
                    .Select(pixel => (ushort)pixel.Value)
                    .ToArray();
                if (starPixels.Count == 0 || backgroundPixels.Length == 0) {
                    return false;
                }

                var (background, sigma) = EstimateBackground(backgroundPixels);
                star.MeanBrightness = starPixels.Sum() / starPixels.Count;
                star.MaxPixelValue = starPixels.Max();
                star.SurroundingMean = background;
                return star.MeanBrightness >= background + Math.Min(0.1 * background, sigma)
                    && starPixels.Count(value => value > background + (3 * sigma)) > minimumNumberOfPixels;
            }

            public static void Calculate(StarDetection.Star star, List<StarDetection.PixelData> pixels, out Measurements measurements) {
                measurements = new Measurements(double.NaN, double.NaN, double.NaN, double.NaN);
                var radius = GetMeasurementRadius(star, pixels);
                var sigma = Math.Max(radius / 2d, 1d);
                for (var iteration = 0; iteration < 3; iteration++) {
                    var center = star.Position;
                    var window = pixels
                        .Select(pixel => (Pixel: pixel, DistanceSq: Square((double)pixel.PosX - center.X) + Square((double)pixel.PosY - center.Y), Flux: pixel.Value - star.SurroundingMean))
                        .Where(sample => sample.DistanceSq <= radius * radius && sample.Flux > 0)
                        .Select(sample => (sample.Pixel, WeightedFlux: sample.Flux * Math.Exp(sample.DistanceSq * (-0.5d / (sigma * sigma)))))
                        .ToList();
                    var sum = window.Sum(sample => sample.WeightedFlux);
                    if (sum <= 0) {
                        return;
                    }

                    star.Position = new Accord.Point(
                        (float)(window.Sum(sample => sample.Pixel.PosX * sample.WeightedFlux) / sum),
                        (float)(window.Sum(sample => sample.Pixel.PosY * sample.WeightedFlux) / sum));
                    if (star.Position.DistanceTo(center) <= 0.01d) {
                        break;
                    }
                }

                radius = GetMeasurementRadius(star, pixels);
                var samples = pixels
                    .Select(pixel => (
                        Distance: Math.Sqrt(Square((double)pixel.PosX - star.Position.X) + Square((double)pixel.PosY - star.Position.Y)),
                        Flux: pixel.Value - star.SurroundingMean,
                        OffsetX: (double)(pixel.PosX - star.Position.X),
                        OffsetY: (double)(pixel.PosY - star.Position.Y)))
                    .Where(sample => sample.Distance <= radius)
                    .ToList();
                var positiveSamples = samples.Where(sample => sample.Flux > 0).ToList();
                if (positiveSamples.Count == 0) {
                    return;
                }

                var totalFlux = positiveSamples.Sum(sample => sample.Flux);
                measurements = new Measurements(
                    CalculateHalfFluxRadius(positiveSamples.Select(sample => (sample.Distance, sample.Flux)), totalFlux),
                    CalculateFwhm(samples.Select(sample => (sample.Distance, sample.Flux)).ToList(), star.MaxPixelValue - star.SurroundingMean),
                    CalculateEccentricity(positiveSamples.Select(sample => (sample.Flux, sample.OffsetX, sample.OffsetY)).ToList()),
                    totalFlux / positiveSamples.Count);
            }

            private static double GetMeasurementRadius(StarDetection.Star star, List<StarDetection.PixelData> pixels) {
                double minX = pixels.Min(pixel => pixel.PosX), maxX = pixels.Max(pixel => pixel.PosX);
                double minY = pixels.Min(pixel => pixel.PosY), maxY = pixels.Max(pixel => pixel.PosY);
                var availableRadius = Math.Min(
                    Math.Min(star.Position.X - minX, maxX - star.Position.X),
                    Math.Min(star.Position.Y - minY, maxY - star.Position.Y)) - 0.5d;
                return Math.Max(1d, Math.Min(Math.Max(star.Radius * 1.5d, 2d), availableRadius));
            }

            private static double CalculateHalfFluxRadius(IEnumerable<(double Distance, double Flux)> samples, double totalFlux) {
                var cumulativeFlux = 0d;
                var previousFlux = 0d;
                var previousRadius = 0d;
                foreach (var (distance, flux) in samples.OrderBy(sample => sample.Distance)) {
                    cumulativeFlux += flux;
                    if (cumulativeFlux < totalFlux / 2d) {
                        previousFlux = cumulativeFlux;
                        previousRadius = distance;
                        continue;
                    }

                    if (cumulativeFlux == previousFlux || distance <= previousRadius) {
                        return distance;
                    }

                    return previousRadius + (((totalFlux / 2d) - previousFlux) / (cumulativeFlux - previousFlux) * (distance - previousRadius));
                }

                return previousRadius;
            }

            private static double CalculateFwhm(List<(double Distance, double Flux)> samples, double peakFlux) {
                if (peakFlux <= 0) {
                    return double.NaN;
                }

                var previousRadius = 0d;
                var previousValue = peakFlux;
                foreach (var bin in samples.GroupBy(sample => (int)Math.Floor(sample.Distance / 0.5d)).OrderBy(bin => bin.Key)) {
                    var radius = bin.Sum(sample => sample.Distance) / bin.Count();
                    var value = bin.Sum(sample => sample.Flux) / bin.Count();
                    if (bin.Key > 0 && value > previousValue) {
                        value = previousValue;
                    }

                    if (value <= peakFlux / 2d) {
                        if (Math.Abs(value - previousValue) < double.Epsilon || radius <= previousRadius) {
                            return 2d * radius;
                        }

                        return 2d * (previousRadius + (((peakFlux / 2d) - previousValue) / (value - previousValue) * (radius - previousRadius)));
                    }

                    previousRadius = radius;
                    previousValue = value;
                }

                return double.NaN;
            }

            private static double CalculateEccentricity(List<(double Flux, double X, double Y)> samples) {
                var totalFlux = samples.Sum(sample => sample.Flux);
                var momentXX = samples.Sum(sample => sample.Flux * sample.X * sample.X) / totalFlux;
                var momentYY = samples.Sum(sample => sample.Flux * sample.Y * sample.Y) / totalFlux;
                var momentXY = samples.Sum(sample => sample.Flux * sample.X * sample.Y) / totalFlux;
                var root = Math.Sqrt(Square(momentXX - momentYY) + (4d * momentXY * momentXY));
                var major = (momentXX + momentYY + root) / 2d;
                var minor = (momentXX + momentYY - root) / 2d;
                return major <= 0 ? double.NaN : Math.Sqrt(Math.Max(0d, 1d - (Math.Max(0d, minor) / major)));
            }

            private static double Median(List<double> sorted) {
                var middle = sorted.Count / 2;
                return sorted.Count % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2d : sorted[middle];
            }

            private static double StandardDeviation(List<double> values, double mean) {
                return Math.Sqrt(values.Sum(value => Square(value - mean)) / values.Count);
            }

            private static double Square(double value) {
                return value * value;
            }
        }
    }
}
