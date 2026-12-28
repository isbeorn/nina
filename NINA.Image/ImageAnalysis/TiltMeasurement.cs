// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
using System;
using System.Collections.Generic;
using System.Linq;

namespace NINA.Image.ImageAnalysis {

    public sealed class TiltMeasurement {
        public const int MinimumStars = 3;
        public IReadOnlyList<double?> Regions { get; }
        public int Stars { get; }
        public double? MedianHfd { get; }
        public double? TiltHfd { get; }
        public double? TiltPercent => 100 * TiltHfd / MedianHfd;
        public double? OffAxisHfd { get; }

        private TiltMeasurement(List<double>[] regions, List<double> all, List<double> outer) {
            Regions = Array.AsReadOnly(regions.Select(Median).ToArray());
            Stars = all.Count;
            MedianHfd = Median(all);
            OffAxisHfd = Median(outer) - Regions[4];
            var corners = new[] { Regions[0], Regions[2], Regions[6], Regions[8] };
            if (corners.All(hfd => hfd.HasValue)) {
                TiltHfd = corners.Max() - corners.Min();
            }
        }

        // Row-major thirds in the original detector coordinates. The outer ring
        // begins at 75% of the physical pixel distance from the center to a corner.
        public static TiltMeasurement Measure(IEnumerable<DetectedStar> stars, int width, int height) {
            if (width <= 0 || height <= 0) { throw new ArgumentOutOfRangeException(); }
            var regions = Enumerable.Range(0, 9).Select(_ => new List<double>()).ToArray();
            var all = new List<double>();
            var outer = new List<double>();
            var cx = width / 2.0;
            var cy = height / 2.0;
            var outerRadiusSquared = 0.75 * 0.75 * (cx * cx + cy * cy);
            foreach (var star in stars) {
                if (star == null) { continue; }
                double x = star.Position.X, y = star.Position.Y, hfd = 2 * star.HFR;
                if (!(x >= 0 && x < width && y >= 0 && y < height && hfd > 0 && double.IsFinite(hfd))) { continue; }
                regions[(int)(3 * y / height) * 3 + (int)(3 * x / width)].Add(hfd);
                all.Add(hfd);
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) >= outerRadiusSquared) {
                    outer.Add(hfd);
                }
            }
            return new TiltMeasurement(regions, all, outer);
        }

        private static double? Median(List<double> values) {
            if (values.Count < MinimumStars) { return null; }
            values.Sort();
            int mid = values.Count / 2;
            return values.Count % 2 == 1 ? values[mid] : values[mid - 1] / 2 + values[mid] / 2;
        }
    }
}
