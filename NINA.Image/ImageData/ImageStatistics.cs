#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Utility;
using NINA.Image.Interfaces;
using System;
using System.Collections.Immutable;

namespace NINA.Image.ImageData {

    public class ImageStatistics : BaseINPC, IImageStatistics {
        public static ImageStatistics EmptyImageStatistics = new ImageStatistics();

        public const int HISTOGRAMRESOLUTION = 100;

        private ImageStatistics() {
        }

        public int BitDepth { get; private set; }
        public double StDev { get; private set; }
        public double Mean { get; private set; }
        public double Median { get; private set; }
        public double MedianAbsoluteDeviation { get; private set; }
        public int Max { get; private set; }
        public long MaxOccurrences { get; private set; }
        public int Min { get; private set; }
        public long MinOccurrences { get; private set; }
        public ImmutableList<OxyPlot.DataPoint> Histogram { get; private set; }

        public static IImageStatistics Create(IImageData imageData) {
            return Create(imageData.Properties, imageData.Data.FlatArray);
        }

        public static IImageStatistics Create(ImageProperties imageProperties, ushort[] array) {
            /* All statistics follow from the number of occurrences of each value, so the pixels are visited only once and just get counted */
            return Create(imageProperties, PixelValueCounter.Count(array), array.Length);
        }

        internal static IImageStatistics Create(ImageProperties imageProperties, ReadOnlySpan<int> pixelValueCounts, int count) {
            using (MyStopWatch.Measure()) {
                long sum = 0;
                long squareSum = 0;
                int min = ushort.MaxValue;
                int max = 0;
                long maxOccurrences = 0;
                long minOccurrences = 0;

                for (int i = 0; i < pixelValueCounts.Length; i++) {
                    long pixelCount = pixelValueCounts[i];
                    if (pixelCount == 0) {
                        continue;
                    }

                    sum += i * pixelCount;
                    squareSum += (long)i * i * pixelCount;

                    if (minOccurrences == 0) {
                        min = i;
                        minOccurrences = pixelCount;
                    }

                    max = i;
                    maxOccurrences = pixelCount;
                }

                double mean = sum / (double)count;
                double variance = (squareSum - count * mean * mean) / (count);
                /* Rounding can turn the variance of an almost constant image slightly negative */
                double stdev = Math.Sqrt(Math.Max(0, variance));

                var occurrences = 0;
                double median = 0d;
                int median1 = 0, median2 = 0;
                var medianlength = count / 2.0;

                /* Determine median out of histogram array */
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
                median = (median1 + median2) / 2.0;

                /* Determine median Absolute Deviation out of histogram array and previously determined median
                 * As the histogram already has the values sorted and we know the median,
                 * we can determine the mad by beginning from the median and step up and down
                 * By doing so we will gain a sorted list automatically, because MAD = DetermineMedian(|xn - median|)
                 * So starting from the median will be 0 (as median - median = 0), going up and down will increment by the steps
                 */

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
                var factor = (double)HISTOGRAMRESOLUTION / maxPossibleValue;
                var histogram = CreateHistogram(pixelValueCounts, maxPossibleValue, factor);

                var statistics = new ImageStatistics();
                statistics.BitDepth = imageProperties.BitDepth;
                statistics.StDev = stdev;
                statistics.Mean = mean;
                statistics.Median = median;
                statistics.MedianAbsoluteDeviation = medianAbsoluteDeviation;
                statistics.Max = max;
                statistics.MaxOccurrences = maxOccurrences;
                statistics.Min = min;
                statistics.MinOccurrences = minOccurrences;
                statistics.Histogram = histogram;
                return statistics;
            }
        }

        private static ImmutableList<OxyPlot.DataPoint> CreateHistogram(ReadOnlySpan<int> pixelValueCounts, ushort maxPossibleValue, double factor) {
            var histogram = ImmutableList.CreateBuilder<OxyPlot.DataPoint>();
            double bin = Math.Floor(0 * factor);
            int occurrences = 0;

            for (int i = 0; i < pixelValueCounts.Length; i++) {
                double currentBin = Math.Floor((double)Math.Min(maxPossibleValue, i) * factor);
                // Equals treats NaN as one bin, which is the only bin when maxPossibleValue is 0
                if (!currentBin.Equals(bin)) {
                    histogram.Add(new OxyPlot.DataPoint(bin, occurrences));
                    bin = currentBin;
                    occurrences = 0;
                }

                occurrences += pixelValueCounts[i];
            }

            histogram.Add(new OxyPlot.DataPoint(bin, occurrences));
            return histogram.ToImmutable();
        }
    }
}