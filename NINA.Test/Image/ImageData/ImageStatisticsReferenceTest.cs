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
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NINA.Test.Image.ImageData {

    /// <summary>
    /// Compares the statistics with a frozen copy of the former implementation, which updated every value for each pixel.
    /// </summary>
    [TestFixture]
    public class ImageStatisticsReferenceTest {
        private static readonly int[] BitDepths = { 1, 8, 10, 12, 14, 16, 17, 20, 32 };

        [TestCaseSource(nameof(PixelCases))]
        public void Create_MatchesReferenceExactly(ushort[] pixels) {
            foreach (var bitDepth in BitDepths) {
                var properties = CreateProperties(pixels.Length, bitDepth);

                ToExactValues(ImageStatistics.Create(properties, pixels)).Should().Equal(CreateReference(properties, pixels), "bit depth is {0}", bitDepth);
            }
        }

        [Test]
        public void Create_MatchesReferenceForClampedInt32Data() {
            var random = new Random(7);
            var pixels = Enumerable.Range(0, 5000).Select(_ => random.Next(-1000, 80000)).ToArray();
            var clamped = pixels.Select(pixel => pixel is < 0 or > ushort.MaxValue ? ushort.MaxValue : (ushort)pixel).ToArray();
            var utility = new ImageDataFactoryTestUtility();
            var imageData = utility.ImageDataFactory.CreateBaseImageData(new ImageArrayInt(pixels), pixels.Length, 1, 16, false, new ImageMetaData());

            ToExactValues(ImageStatistics.Create(imageData)).Should().Equal(CreateReference(imageData.Properties, clamped));
        }

        [Test]
        public void Create_CanRunConcurrently() {
            var pixels = Enumerable.Range(0, 8).Select(seed => CreateNoise(20000 + seed, 1000 * seed, 3000)).ToArray();
            var actual = new double[pixels.Length][];

            Parallel.For(0, pixels.Length, i => actual[i] = ToExactValues(ImageStatistics.Create(CreateProperties(pixels[i].Length, 16), pixels[i])));

            for (var i = 0; i < pixels.Length; i++) {
                actual[i].Should().Equal(CreateReference(CreateProperties(pixels[i].Length, 16), pixels[i]));
            }
        }

        private static IEnumerable<TestCaseData> PixelCases() {
            yield return CreateCase("Empty", Array.Empty<ushort>());
            foreach (var length in new[] { 1, 2, 3, 7, 4096, 4097 }) {
                foreach (var value in new ushort[] { 0, 1234, ushort.MaxValue }) {
                    yield return CreateCase($"Constant {value} x {length}", Enumerable.Repeat(value, length).ToArray());
                }

                yield return CreateCase($"Full range noise x {length}", CreateNoise(length, 0, ushort.MaxValue + 1));
                yield return CreateCase($"Narrow noise x {length}", CreateNoise(length, 1000, 300));
                yield return CreateCase($"Clipped noise x {length}", CreateNoise(length, 60000, 11000));
                yield return CreateCase($"Black and white x {length}", CreateNoise(length, 0, 2).Select(pixel => (ushort)(pixel * ushort.MaxValue)).ToArray());
            }

            yield return CreateCase("Every value once", Enumerable.Range(0, ushort.MaxValue + 1).Select(value => (ushort)value).ToArray());
            yield return CreateCase("Every value once, descending", Enumerable.Range(0, ushort.MaxValue + 1).Select(value => (ushort)(ushort.MaxValue - value)).ToArray());
        }

        private static TestCaseData CreateCase(string name, ushort[] pixels) {
            return new TestCaseData(pixels).SetArgDisplayNames(name);
        }

        private static ushort[] CreateNoise(int length, int offset, int range) {
            var random = new Random(length + offset);
            return Enumerable.Range(0, length).Select(_ => (ushort)Math.Min(ushort.MaxValue, offset + random.Next(range))).ToArray();
        }

        private static ImageProperties CreateProperties(int length, int bitDepth) {
            return new ImageProperties(width: length, height: 1, bitDepth: bitDepth, isBayered: false, gain: 0, offset: 0);
        }

        private static double[] ToExactValues(IImageStatistics statistics) {
            var values = new List<double> {
                statistics.BitDepth,
                statistics.Mean,
                statistics.StDev,
                statistics.Median,
                statistics.MedianAbsoluteDeviation,
                statistics.Min,
                statistics.MinOccurrences,
                statistics.Max,
                statistics.MaxOccurrences
            };
            values.AddRange(statistics.Histogram.SelectMany(point => new[] { point.X, point.Y }));
            return values.ToArray();
        }

        private static double[] CreateReference(ImageProperties imageProperties, ushort[] array) {
            long sum = 0;
            long squareSum = 0;
            int count = array.Length;
            ushort min = ushort.MaxValue;
            ushort oldmin = min;
            ushort max = 0;
            ushort oldmax = max;
            long maxOccurrences = 0;
            long minOccurrences = 0;

            int[] pixelValueCounts = new int[ushort.MaxValue + 1];
            for (var i = 0; i < array.Length; i++) {
                ushort val = array[i];

                sum += val;
                squareSum += (long)val * val;

                pixelValueCounts[val]++;

                min = Math.Min(min, val);
                if (min != oldmin) {
                    minOccurrences = 0;
                }
                if (val == min) {
                    minOccurrences += 1;
                }

                max = Math.Max(max, val);
                if (max != oldmax) {
                    maxOccurrences = 0;
                }
                if (val == max) {
                    maxOccurrences += 1;
                }

                oldmin = min;
                oldmax = max;
            }

            double mean = sum / (double)count;
            double variance = (squareSum - count * mean * mean) / (count);
            double stdev = Math.Sqrt(variance);

            var occurrences = 0;
            int median1 = 0, median2 = 0;
            var medianlength = array.Length / 2.0;

            for (int i = 0; i <= ushort.MaxValue; i++) {
                occurrences += pixelValueCounts[i];
                if (occurrences > medianlength) {
                    median1 = i;
                    median2 = i;
                    break;
                } else if (occurrences == medianlength) {
                    median1 = i;
                    for (int j = i + 1; j <= ushort.MaxValue; j++) {
                        if (pixelValueCounts[j] > 0) {
                            median2 = j;
                            break;
                        }
                    }
                    break;
                }
            }
            double median = (median1 + median2) / 2.0;

            var medianAbsoluteDeviation = 0.0d;
            occurrences = 0;
            var idxDown = median1;
            var idxUp = median2;
            while (true) {
                if (idxDown >= 0 && idxDown != idxUp) {
                    occurrences += pixelValueCounts[idxDown] + pixelValueCounts[idxUp];
                } else {
                    occurrences += pixelValueCounts[idxUp];
                }

                if (occurrences > medianlength) {
                    medianAbsoluteDeviation = Math.Abs(idxUp - median);
                    break;
                }

                idxUp++;
                idxDown--;
                if (idxUp > ushort.MaxValue) {
                    break;
                }
            }

            var maxPossibleValue = (ushort)((1 << imageProperties.BitDepth) - 1);
            var factor = (double)ImageStatistics.HISTOGRAMRESOLUTION / maxPossibleValue;
            var histogram = pixelValueCounts
                .Select((value, index) => new { Index = index, Value = value })
                .GroupBy(
                    x => Math.Floor((double)Math.Min(maxPossibleValue, x.Index) * factor),
                    x => x.Value)
                .Select(g => new OxyPlot.DataPoint(g.Key, g.Sum()))
                .OrderBy(item => item.X);

            return new double[] { imageProperties.BitDepth, mean, stdev, median, medianAbsoluteDeviation, min, minOccurrences, max, maxOccurrences }
                .Concat(histogram.SelectMany(point => new[] { point.X, point.Y }))
                .ToArray();
        }
    }
}
