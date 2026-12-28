#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using Accord.Imaging;
using Accord.Imaging.Filters;
using Accord.Math.Geometry;
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Point = Accord.Point;

namespace NINA.Image.ImageAnalysis {

    public class StarDetection : IStarDetection {
        private const int _maxWidth = 1552;

        public string Name => "NINA";

        public string ContentId => this.GetType().FullName;

        private class State {
            public IImageArray _iarr;
            public ImageProperties imageProperties;
            public BitmapSource _originalBitmapSource;
            public double _resizefactor;
            public double _inverseResizefactor;
            public int _minStarSize;
            public int _maxStarSize;
        }

        private static State GetInitialState(IRenderedImage renderedImage, StarDetectionParams p) {
            var state = new State();
            var imageData = renderedImage.RawImageData;
            state.imageProperties = imageData.Properties;

            state._iarr = imageData.Data;
            //If image was debayered, use debayered array for star HFR and local maximum identification
            if (state.imageProperties.IsBayered && (renderedImage is IDebayeredImage)) {
                var debayeredImage = (IDebayeredImage)renderedImage;
                var lum = debayeredImage.DebayeredData?.ReadOnlyLum;
                if (lum != null && lum.Length > 0) {
                    state._iarr = new ImageArray(lum);
                }
            }

            state._originalBitmapSource = renderedImage.Image;
            state._resizefactor = 1.0;
            if (state.imageProperties.Width > _maxWidth) {
                if (p.Sensitivity == StarSensitivityEnum.Highest) {
                    state._resizefactor = Math.Max(2 / 3d, (double)_maxWidth / state.imageProperties.Width);
                } else if (p.Sensitivity == StarSensitivityEnum.High) {
                    // When setting the sensitivity to high the algorithm will rescale smarter by adjusting the scale based on the image scale based on focal length and pixel size
                    // This will result in less resizing compared to normal which will take a bit longer, but should yield a much better detection result
                    var pixelSize = renderedImage.RawImageData.MetaData.Camera.PixelSize;
                    var fl = renderedImage.RawImageData.MetaData.Telescope.FocalLength;
                    var imageScale = Astrometry.AstroUtil.ArcsecPerPixel(pixelSize, fl);

                    if (double.IsNaN(imageScale)) {
                        Logger.Warning("Image scale could not be determined for star detection");
                        state._resizefactor = Math.Max(1 / 2d, (double)_maxWidth / state.imageProperties.Width);
                    } else {
                        state._resizefactor = 1.0;
                        if (imageScale < 0.5) {
                            state._resizefactor = 1 / 4d;
                        }
                        if (imageScale >= 0.5 && imageScale <= 1.5) {
                            state._resizefactor = 1 / 3d;
                        }
                        if (imageScale >= 1.5 && imageScale <= 2.5) {
                            state._resizefactor = 1 / 2d;
                        }
                        if (imageScale > 1.5) {
                            state._resizefactor = Math.Max(2 / 3d, (double)_maxWidth / state.imageProperties.Width);
                        }
                    }
                } else {
                    state._resizefactor = (double)_maxWidth / state.imageProperties.Width;
                }
            }
            state._inverseResizefactor = 1.0 / state._resizefactor;

            state._minStarSize = (int)Math.Floor(5 * state._resizefactor);
            //Prevent Hotpixels to be detected
            if (state._minStarSize < 2) {
                state._minStarSize = 2;
            }

            state._maxStarSize = (int)Math.Ceiling(150 * state._resizefactor);

            Logger.Trace($"Star Detection initialized using resizeFactor: {state._resizefactor}, minimum star size: {state._minStarSize}");

            return state;
        }

        public class Star {

            // Measure shape/flux out to 1.5x the detected star radius so the aperture includes
            // most of the stellar profile wings without expanding too far into local background
            // or neighboring sources.
            private const double MeasurementRadiusScale = 1.5d;

            // Use 0.5 px radial bins for the azimuthally averaged profile to keep enough
            // sub-pixel resolution for the FWHM half-maximum crossing while still smoothing
            // pixel-grid noise.
            private const double RadialProfileBinWidth = 0.5d;

            private const int CentroidMaxIterations = 3;
            private const double CentroidConvergencePixels = 0.01d;

            public double Radius { get; init; }
            public Rectangle Rectangle { get; init; }
            public double MeanBrightness { get; set; }
            public double SurroundingMean { get; set; }
            public double MaxPixelValue { get; set; }
            public Point Position { get; set; }
            public double HFR { get; private set; }
            public double FWHM { get; private set; }
            public double Eccentricity { get; private set; }
            public double Average { get; private set; }

            public void Calculate(List<PixelData> pixelData) {
                ResetMeasurements();

                if (pixelData.Count == 0) {
                    return;
                }

                using var values = new ScratchBuffer<double>(pixelData.Count);
                using var runs = new ScratchBuffer<PixelRun>(pixelData.Count);
                Measure(StarPixels.FromList(pixelData, values.Span, runs.Span));
            }

            /// <summary>
            /// Measures the star from all pixels of a region of the image
            /// </summary>
            internal void Calculate(ushort[] image, int imageWidth, Rectangle region) {
                ResetMeasurements();

                using var runs = new ScratchBuffer<PixelRun>(region.Width);
                Measure(StarPixels.FromImage(image, imageWidth, region, runs.Span));
            }

            private void ResetMeasurements() {
                this.HFR = double.NaN;
                this.FWHM = double.NaN;
                this.Eccentricity = double.NaN;
                this.Average = double.NaN;
            }

            private void Measure(StarPixels pixels) {
                var centroidRadius = GetMeasurementRadius(this.Position, pixels.Bounds);
                var (Center, TotalFlux) = CalculateCentroid(pixels, this.Position, centroidRadius);
                if (TotalFlux <= 0) {
                    return;
                }

                this.Position = Center;

                var measurementRadius = GetMeasurementRadius(this.Position, pixels.Bounds);
                var window = pixels.Bounds.Around(this.Position, measurementRadius);
                var capacity = pixels.CountWithin(window);
                using var buffer = new ScratchBuffer<double>(4 * capacity);
                var samples = new RadialSamples(buffer.Span, capacity);
                samples = samples[..CollectRadialSamples(pixels, window, this.Position, measurementRadius, samples)];
                if (samples.Length == 0) {
                    return;
                }

                var totalFlux = 0d;
                var positiveSampleCount = 0;
                var maxDistance = samples.Distance[0];
                for (var i = 0; i < samples.Length; i++) {
                    totalFlux += Math.Max(samples.Flux[i], 0);
                    positiveSampleCount += samples.Flux[i] > 0 ? 1 : 0;
                    maxDistance = Math.Max(maxDistance, samples.Distance[i]);
                }

                if (totalFlux <= 0) {
                    return;
                }

                this.Average = positiveSampleCount > 0 ? totalFlux / positiveSampleCount : double.NaN;
                this.HFR = CalculateHalfFluxRadius(samples, totalFlux, maxDistance);
                this.FWHM = CalculateFwhm(samples, maxDistance);
                this.Eccentricity = CalculateEccentricity(samples);
            }

            private double GetMeasurementRadius(Point center, PixelBounds bounds) {
                double minX = bounds.MinX, maxX = bounds.MaxX;
                double minY = bounds.MinY, maxY = bounds.MaxY;
                var availableRadius = Math.Min(
                    Math.Min(center.X - minX, maxX - center.X),
                    Math.Min(center.Y - minY, maxY - center.Y)) - 0.5d;

                var requestedRadius = Math.Max(this.Radius * MeasurementRadiusScale, 2d);
                return Math.Max(1d, Math.Min(requestedRadius, availableRadius));
            }

            private (Point Center, double TotalFlux) CalculateCentroid(StarPixels pixels, Point center, double radius) {
                // Windowed centroiding with a circular Gaussian weight follows the standard
                // weighted-moment source-extraction approach used in SExtractor. See
                // Bertin & Arnouts (1996), https://doi.org/10.1051/aas:1996164 and
                // https://sextractor.readthedocs.io/en/latest/PositionWin.html
                var sigma = GetWindowSigma(radius);
                var currentCenter = center;
                var lastTotalFlux = 0d;
                var radiusSq = radius * radius;
                var negHalfInvSigmaSq = -0.5d / (sigma * sigma);

                for (var iteration = 0; iteration < CentroidMaxIterations; iteration++) {
                    var window = pixels.Bounds.Around(currentCenter, radius);

                    // The Gaussian is the product of its two axes, so one exponential per row and column is enough
                    using var rowDistSq = new ScratchBuffer<double>(window.Height);
                    using var rowWeight = new ScratchBuffer<double>(window.Height);
                    for (var row = 0; row < window.Height; row++) {
                        var dy = (double)window.MinY + row - currentCenter.Y;
                        rowDistSq.Span[row] = dy * dy;
                        rowWeight.Span[row] = Math.Exp(dy * dy * negHalfInvSigmaSq);
                    }

                    var sumWeightedFlux = 0d;
                    var sumX = 0d;
                    var sumY = 0d;
                    var sumFlux = 0d;
                    foreach (var pixelRun in pixels.Runs) {
                        var run = pixels.Clip(pixelRun, window);
                        if (run.Length <= 0) {
                            continue;
                        }

                        var dx = (double)run.X - currentCenter.X;
                        var distSqX = dx * dx;
                        var distSqY = rowDistSq.Span.Slice(run.Y - window.MinY, run.Length);
                        var weightY = rowWeight.Span.Slice(run.Y - window.MinY, run.Length);
                        var runWeightedFlux = 0d;
                        var runY = 0d;
                        for (int i = 0, index = run.Start; i < distSqY.Length; i++, index += pixels.Stride) {
                            var flux = pixels[index] - SurroundingMean;
                            if (distSqX + distSqY[i] > radiusSq || flux <= 0) {
                                continue;
                            }

                            var weightedFlux = flux * weightY[i];
                            runWeightedFlux += weightedFlux;
                            runY += (run.Y + i) * weightedFlux;
                            sumFlux += flux;
                        }

                        var weightX = Math.Exp(distSqX * negHalfInvSigmaSq);
                        sumWeightedFlux += runWeightedFlux * weightX;
                        sumX += run.X * (runWeightedFlux * weightX);
                        sumY += runY * weightX;
                    }

                    if (sumWeightedFlux <= 0) {
                        return (currentCenter, 0);
                    }

                    var refinedCenter = new Point((float)(sumX / sumWeightedFlux), (float)(sumY / sumWeightedFlux));
                    lastTotalFlux = sumFlux;
                    if (refinedCenter.DistanceTo(currentCenter) <= CentroidConvergencePixels) {
                        return (refinedCenter, lastTotalFlux);
                    }

                    currentCenter = refinedCenter;
                }

                return (currentCenter, lastTotalFlux);
            }

            private static double GetWindowSigma(double radius) {
                return Math.Max(radius / 2d, 1d);
            }

            private int CollectRadialSamples(StarPixels pixels, PixelBounds window, Point center, double radius, RadialSamples samples) {
                var sampleCount = 0;
                foreach (var pixelRun in pixels.Runs) {
                    var run = pixels.Clip(pixelRun, window);
                    var dx = (double)run.X - center.X;
                    for (int i = 0, index = run.Start; i < run.Length; i++, index += pixels.Stride) {
                        var y = run.Y + i;
                        var dy = (double)y - center.Y;
                        var distance = Math.Sqrt((dx * dx) + (dy * dy));
                        if (distance > radius) {
                            continue;
                        }

                        samples.Distance[sampleCount] = distance;
                        samples.Flux[sampleCount] = pixels[index] - SurroundingMean;
                        samples.OffsetX[sampleCount] = run.X - center.X;
                        samples.OffsetY[sampleCount] = y - center.Y;
                        sampleCount++;
                    }
                }

                return sampleCount;
            }

            private static double CalculateHalfFluxRadius(RadialSamples samples, double totalFlux, double maxDistance) {
                // Curve-of-growth HFR: sort background-subtracted flux by radius and interpolate
                // the radius at which the enclosed flux reaches 50% of the total enclosed flux.
                // This follows the standard half-light / half-flux radius definition rather than
                // the older first-moment HFD approximation. For autofocus/HFD context, see:
                // Larry Weber & Steve Brady, "Fast Auto-Focus Method and Software for CCD-based
                // Telescopes" (CCDWare), http://www.ccdware.com/Files/ITS%20Paper.pdf
                var targetFlux = totalFlux / 2d;

                // Sorting is only necessary within the radial bin in which the target is reached
                using var binFluxes = new ScratchBuffer<double>(GetRadialBin(maxDistance) + 1);
                binFluxes.Span.Clear();
                for (var i = 0; i < samples.Length; i++) {
                    if (samples.Flux[i] <= 0) {
                        continue;
                    }

                    binFluxes.Span[GetRadialBin(samples.Distance[i])] += samples.Flux[i];
                }

                var cumulativeFlux = 0d;
                var targetBin = 0;
                while (targetBin < binFluxes.Span.Length && cumulativeFlux + binFluxes.Span[targetBin] < targetFlux) {
                    cumulativeFlux += binFluxes.Span[targetBin];
                    targetBin++;
                }

                using var binSamples = new ScratchBuffer<(double Distance, int Index)>(samples.Length);
                var binSampleCount = 0;
                var previousFlux = cumulativeFlux;
                var previousRadius = 0d;
                for (var i = 0; i < samples.Length; i++) {
                    if (samples.Flux[i] <= 0) {
                        continue;
                    }

                    var bin = GetRadialBin(samples.Distance[i]);
                    if (bin < targetBin) {
                        previousRadius = Math.Max(previousRadius, samples.Distance[i]);
                    } else if (bin == targetBin) {
                        binSamples.Span[binSampleCount++] = (samples.Distance[i], i);
                    }
                }

                // Samples at the same distance keep their order
                var sortedSamples = binSamples.Span[..binSampleCount];
                sortedSamples.Sort();
                foreach (var (distance, index) in sortedSamples) {
                    cumulativeFlux += samples.Flux[index];
                    if (cumulativeFlux < targetFlux) {
                        previousFlux = cumulativeFlux;
                        previousRadius = distance;
                        continue;
                    }

                    if (cumulativeFlux == previousFlux || distance <= previousRadius) {
                        return distance;
                    }

                    var fraction = (targetFlux - previousFlux) / (cumulativeFlux - previousFlux);
                    return previousRadius + (fraction * (distance - previousRadius));
                }

                return previousRadius;
            }

            private static int GetRadialBin(double distance) {
                return (int)(distance / RadialProfileBinWidth);
            }

            private double CalculateFwhm(RadialSamples samples, double maxDistance) {
                // FWHM is measured from the azimuthally averaged, background-subtracted radial
                // profile and linearly interpolated at the half-maximum crossing. This is a
                // standard stellar profile width measure; compare the open Photutils radial
                // profile documentation, which treats background-subtracted radial profiles and
                // FWHM estimation from them:
                // https://photutils.readthedocs.io/en/stable/user_guide/profiles.html
                // https://photutils.readthedocs.io/en/stable/api/photutils.profiles.RadialProfile.html
                var peakFlux = MaxPixelValue - SurroundingMean;
                if (peakFlux <= 0) {
                    return double.NaN;
                }

                var halfMaximum = peakFlux / 2d;
                var binCount = GetRadialBin(maxDistance) + 1;
                using var binSums = new ScratchBuffer<double>(2 * binCount);
                using var binCounts = new ScratchBuffer<int>(binCount);
                binSums.Span.Clear();
                binCounts.Span.Clear();
                var sums = binSums.Span[..binCount];
                var distanceSums = binSums.Span[binCount..];
                var counts = binCounts.Span;

                for (var i = 0; i < samples.Length; i++) {
                    var index = GetRadialBin(samples.Distance[i]);
                    sums[index] += samples.Flux[i];
                    distanceSums[index] += samples.Distance[i];
                    counts[index]++;
                }

                var previousRadius = 0d;
                var previousValue = peakFlux;

                for (var i = 0; i < binCount; i++) {
                    if (counts[i] == 0) {
                        continue;
                    }

                    var radius = distanceSums[i] / counts[i];
                    var value = sums[i] / counts[i];
                    if (i > 0 && value > previousValue) {
                        value = previousValue;
                    }

                    if (value <= halfMaximum) {
                        if (Math.Abs(value - previousValue) < double.Epsilon || radius <= previousRadius) {
                            return 2d * radius;
                        }

                        var fraction = (halfMaximum - previousValue) / (value - previousValue);
                        var halfMaxRadius = previousRadius + (fraction * (radius - previousRadius));
                        return 2d * halfMaxRadius;
                    }

                    previousRadius = radius;
                    previousValue = value;
                }

                return double.NaN;
            }

            private static double CalculateEccentricity(RadialSamples samples) {
                // Eccentricity from background-subtracted, flux-weighted second central moments
                // within the local measurement aperture:
                // e = sqrt(1 - lambda_minor / lambda_major), where the lambdas are the
                // covariance-matrix eigenvalues of the source profile. This is the standard
                // moment-based shape formalism used in source extraction; see
                // Bertin & Arnouts (1996), SExtractor, A&AS 117, 393,
                // https://doi.org/10.1051/aas:1996164

                var totalFlux = 0d;
                var momentXX = 0d;
                var momentYY = 0d;
                var momentXY = 0d;
                for (var i = 0; i < samples.Length; i++) {
                    var flux = samples.Flux[i];
                    if (flux <= 0) {
                        continue;
                    }

                    var dx = samples.OffsetX[i];
                    var dy = samples.OffsetY[i];
                    totalFlux += flux;
                    momentXX += flux * dx * dx;
                    momentYY += flux * dy * dy;
                    momentXY += flux * dx * dy;
                }

                if (totalFlux <= 0) {
                    return double.NaN;
                }

                momentXX /= totalFlux;
                momentYY /= totalFlux;
                momentXY /= totalFlux;

                var trace = momentXX + momentYY;
                var determinantTerm = ((momentXX - momentYY) * (momentXX - momentYY)) + (4d * momentXY * momentXY);
                var root = Math.Sqrt(Math.Max(0d, determinantTerm));
                var major = (trace + root) / 2d;
                var minor = (trace - root) / 2d;

                if (major <= 0) {
                    return double.NaN;
                }

                minor = Math.Max(0d, minor);
                return Math.Sqrt(Math.Max(0d, 1d - (minor / major)));
            }

            public DetectedStar ToDetectedStar() {
                return new DetectedStar() {
                    HFR = HFR,
                    FWHM = FWHM,
                    Eccentricity = Eccentricity,
                    Position = Position,
                    AverageBrightness = Average,
                    MaxBrightness = MaxPixelValue,
                    Background = SurroundingMean,
                    BoundingBox = Rectangle
                };
            }
        }

        public record PixelData(int PosX, int PosY, double Value);

        /// <summary>
        /// Pixels with the same X and ascending Y coordinates
        /// </summary>
        private readonly record struct PixelRun(int X, int Y, int Length, int Start);

        /// <summary>
        /// Pixels of a star in the order in which the measurements accumulate them, either in place in the image or copied from a list
        /// </summary>
        private readonly ref struct StarPixels {
            private readonly ReadOnlySpan<ushort> image;
            private readonly ReadOnlySpan<double> values;

            private StarPixels(ReadOnlySpan<ushort> image, ReadOnlySpan<double> values, int stride, ReadOnlySpan<PixelRun> runs, PixelBounds bounds) {
                this.image = image;
                this.values = values;
                Stride = stride;
                Runs = runs;
                Bounds = bounds;
            }

            public double this[int index] => image.IsEmpty ? values[index] : image[index];

            /// <summary>
            /// Distance between the values of a run
            /// </summary>
            public int Stride { get; }

            public ReadOnlySpan<PixelRun> Runs { get; }
            public PixelBounds Bounds { get; }

            public static StarPixels FromImage(ushort[] image, int imageWidth, Rectangle region, Span<PixelRun> runs) {
                for (var i = 0; i < region.Width; i++) {
                    runs[i] = new PixelRun(region.X + i, region.Y, region.Height, region.X + i + (region.Y * imageWidth));
                }

                return new StarPixels(image, default, imageWidth, runs, new PixelBounds(region.Left, region.Right - 1, region.Top, region.Bottom - 1));
            }

            public static StarPixels FromList(List<PixelData> pixels, Span<double> values, Span<PixelRun> runs) {
                var runCount = 0;
                int minX = int.MaxValue, maxX = int.MinValue;
                int minY = int.MaxValue, maxY = int.MinValue;
                for (var i = 0; i < pixels.Count; i++) {
                    var pixel = pixels[i];
                    values[i] = pixel.Value;
                    minX = Math.Min(minX, pixel.PosX);
                    maxX = Math.Max(maxX, pixel.PosX);
                    minY = Math.Min(minY, pixel.PosY);
                    maxY = Math.Max(maxY, pixel.PosY);

                    if (runCount > 0 && runs[runCount - 1] is var last && last.X == pixel.PosX && last.Y + last.Length == pixel.PosY) {
                        runs[runCount - 1] = last with { Length = last.Length + 1 };
                    } else {
                        runs[runCount++] = new PixelRun(pixel.PosX, pixel.PosY, 1, i);
                    }
                }

                return new StarPixels(default, values, 1, runs[..runCount], new PixelBounds(minX, maxX, minY, maxY));
            }

            /// <summary>
            /// The part of the run within the window. The length is not positive if there is none.
            /// </summary>
            public PixelRun Clip(PixelRun run, PixelBounds window) {
                if (run.X < window.MinX || run.X > window.MaxX) {
                    return default;
                }

                var y = Math.Max(run.Y, window.MinY);
                return new PixelRun(run.X, y, Math.Min(run.Y + run.Length - 1, window.MaxY) - y + 1, run.Start + ((y - run.Y) * Stride));
            }

            public int CountWithin(PixelBounds window) {
                var count = 0;
                foreach (var run in Runs) {
                    count += Math.Max(0, Clip(run, window).Length);
                }

                return count;
            }
        }

        /// <summary>
        /// Inclusive range of pixel coordinates
        /// </summary>
        private readonly record struct PixelBounds(int MinX, int MaxX, int MinY, int MaxY) {
            public int Height => Math.Max(0, MaxY - MinY + 1);

            /// <summary>
            /// The part of the bounds that contains all pixels up to the radius
            /// </summary>
            public PixelBounds Around(Point center, double radius) {
                return new PixelBounds(
                    LowerLimit(center.X - radius, MinX),
                    UpperLimit(center.X + radius, MaxX),
                    LowerLimit(center.Y - radius, MinY),
                    UpperLimit(center.Y + radius, MaxY));
            }

            private static int LowerLimit(double value, int min) {
                return value > min ? (int)Math.Floor(value) : min;
            }

            private static int UpperLimit(double value, int max) {
                return value < max ? (int)Math.Ceiling(value) : max;
            }
        }

        /// <summary>
        /// Background-subtracted pixels within the measurement aperture as one span per field
        /// </summary>
        private readonly ref struct RadialSamples {

            public RadialSamples(Span<double> buffer, int length) {
                Distance = buffer[..length];
                Flux = buffer.Slice(length, length);
                OffsetX = buffer.Slice(2 * length, length);
                OffsetY = buffer.Slice(3 * length, length);
            }

            private RadialSamples(Span<double> distance, Span<double> flux, Span<double> offsetX, Span<double> offsetY) {
                Distance = distance;
                Flux = flux;
                OffsetX = offsetX;
                OffsetY = offsetY;
            }

            public Span<double> Distance { get; }
            public Span<double> Flux { get; }
            public Span<double> OffsetX { get; }
            public Span<double> OffsetY { get; }
            public int Length => Distance.Length;

            public RadialSamples Slice(int start, int length) {
                return new RadialSamples(Distance.Slice(start, length), Flux.Slice(start, length), OffsetX.Slice(start, length), OffsetY.Slice(start, length));
            }
        }

        /// <summary>
        /// Uninitialized memory that is given back at the end of the using scope
        /// </summary>
        private readonly ref struct ScratchBuffer<T> where T : unmanaged {
            // The pool rounds up to a power of two. The next one belongs to the large object heap.
            private const int MaxPooledBytes = 65536;

            private readonly T[] array;
            private readonly ScratchMemory.Block block;

            public ScratchBuffer(int length) {
                int byteCount = length * Unsafe.SizeOf<T>();

                if (byteCount <= MaxPooledBytes) {
                    array = ArrayPool<T>.Shared.Rent(length);
                    Span = array.AsSpan(0, length);
                } else {
                    block = ScratchMemory.Shared.Rent(byteCount);
                    Span = MemoryMarshal.Cast<byte, T>(block.Span);
                }
            }

            public Span<T> Span { get; }

            public void Dispose() {
                if (array != null) {
                    ArrayPool<T>.Shared.Return(array);
                } else {
                    block.Dispose();
                }
            }
        }

        public async Task<StarDetectionResult> Detect(IRenderedImage image, PixelFormat pf, StarDetectionParams p, IProgress<ApplicationStatus> progress, CancellationToken token) {
            var result = new StarDetectionResult();
            Bitmap bitmapToAnalyze = null;
            try {
                using (MyStopWatch.Measure()) {
                    progress?.Report(new ApplicationStatus() { Status = "Preparing image for star detection" });

                    var state = GetInitialState(image, p);
                    bitmapToAnalyze = GrayConversion.ToGray8(state._originalBitmapSource);

                    token.ThrowIfCancellationRequested();

                    /* Perform initial noise reduction on full size image if necessary */
                    if (p.NoiseReduction != NoiseReductionEnum.None) {
                        bitmapToAnalyze = ReduceNoise(bitmapToAnalyze, p);
                    }

                    /* Resize to speed up manipulation */
                    bitmapToAnalyze = DetectionUtility.ResizeForDetection(bitmapToAnalyze, _maxWidth, state._resizefactor);

                    /* prepare image for structure detection */
                    PrepareForStructureDetection(bitmapToAnalyze, p, token);

                    progress?.Report(new ApplicationStatus() { Status = "Detecting structures" });

                    /* get structure info */
                    var blobCounter = DetectStructures(bitmapToAnalyze, token);

                    progress?.Report(new ApplicationStatus() { Status = "Analyzing stars" });

                    result.StarList = IdentifyStars(p, state, blobCounter, bitmapToAnalyze, result, token, out var detectedStars);

                    token.ThrowIfCancellationRequested();

                    if (result.StarList.Count > 0) {
                        var validHfrValues = result.StarList.Select(star => star.HFR).Where(hfr => !double.IsNaN(hfr)).ToList();
                        result.DetectedStars = detectedStars;

                        if (validHfrValues.Count > 0) {
                            var mean = validHfrValues.Average();
                            var stdDev = 0d;
                            if (validHfrValues.Count > 1) {
                                stdDev = Math.Sqrt(validHfrValues.Sum(hfr => (hfr - mean) * (hfr - mean)) / (validHfrValues.Count - 1));
                            }

                            var validFwhmValues = result.StarList.Select(star => star.FWHM).Where(fwhm => !double.IsNaN(fwhm)).ToList();
                            var averageFwhm = validFwhmValues.Count > 0 ? validFwhmValues.Average() : double.NaN;
                            var validEccentricities = result.StarList.Select(star => star.Eccentricity).Where(ecc => !double.IsNaN(ecc)).ToList();
                            var averageEccentricity = validEccentricities.Count > 0 ? validEccentricities.Average() : double.NaN;

                            Logger.Info($"Average HFR: {mean}, Average FWHM: {averageFwhm}, Average Eccentricity: {averageEccentricity}, HFR σ: {stdDev}, Detected Stars {detectedStars}, Sensitivity {p.Sensitivity}, ResizeFactor: {Math.Round(state._resizefactor, 2)}");

                            result.AverageHFR = mean;
                            result.AverageFWHM = averageFwhm;
                            result.AverageEccentricity = averageEccentricity;
                            result.HFRStdDev = stdDev;
                        }
                    }
                }
            } catch (OperationCanceledException) {
            } finally {
                progress?.Report(new ApplicationStatus() { Status = string.Empty });
                bitmapToAnalyze?.Dispose();
            }
            return result;
        }

        private static bool InROI(Bitmap bitmapToAnalyze, StarDetectionParams p, Blob blob) {
            return DetectionUtility.InROI(
                new Size(width: bitmapToAnalyze.Width, height: bitmapToAnalyze.Height),
                blob: blob.Rectangle,
                outerCropRatio: p.OuterCropRatio,
                innerCropRatio: p.InnerCropRatio);
        }

        private static List<DetectedStar> IdentifyStars(StarDetectionParams p, State state, BlobCounter blobCounter, Bitmap bitmapToAnalyze, StarDetectionResult result, CancellationToken token, out int detectedStars) {
            using (MyStopWatch.Measure()) {
                detectedStars = 0;
                Blob[] blobs = blobCounter.GetObjectsInformation();
                SimpleShapeChecker checker = new SimpleShapeChecker();
                List<Star> starList = new List<Star>();
                double sumRadius = 0;
                double sumSquares = 0;
                int minimumNumberOfPixels = (int)Math.Ceiling(Math.Max(state._originalBitmapSource.PixelWidth, state._originalBitmapSource.PixelHeight) / 1000d);
                using var valueCounts = new ScratchBuffer<int>(ushort.MaxValue + 1);
                foreach (Blob blob in blobs) {
                    token.ThrowIfCancellationRequested();

                    if (blob.Rectangle.Width > state._maxStarSize
                        || blob.Rectangle.Height > state._maxStarSize
                        || blob.Rectangle.Width < state._minStarSize
                        || blob.Rectangle.Height < state._minStarSize) {
                        continue;
                    }

                    // If camera cannot subSample, but crop ratio is set, use blobs that are either within or without the ROI
                    if (p.UseROI && !InROI(bitmapToAnalyze, p, blob)) {
                        continue;
                    }

                    var points = blobCounter.GetBlobsEdgePoints(blob);
                    var rect = new Rectangle((int)Math.Floor(blob.Rectangle.X * state._inverseResizefactor), (int)Math.Floor(blob.Rectangle.Y * state._inverseResizefactor), (int)Math.Ceiling(blob.Rectangle.Width * state._inverseResizefactor), (int)Math.Ceiling(blob.Rectangle.Height * state._inverseResizefactor));

                    //Build a rectangle that encompasses the blob
                    int largeRectXPos = Math.Max(rect.X - rect.Width, 0);
                    int largeRectYPos = Math.Max(rect.Y - rect.Height, 0);
                    int largeRectWidth = rect.Width * 3;
                    if (largeRectXPos + largeRectWidth > state.imageProperties.Width) { largeRectWidth = state.imageProperties.Width - largeRectXPos; }
                    int largeRectHeight = rect.Height * 3;
                    if (largeRectYPos + largeRectHeight > state.imageProperties.Height) { largeRectHeight = state.imageProperties.Height - largeRectYPos; }
                    var largeRect = new Rectangle(largeRectXPos, largeRectYPos, largeRectWidth, largeRectHeight);

                    //Star is circle
                    Star s;
                    if (checker.IsCircle(points, out Point centerPoint, out float radius)) {
                        s = new Star { Position = new Point(centerPoint.X * (float)state._inverseResizefactor, centerPoint.Y * (float)state._inverseResizefactor), Radius = radius * state._inverseResizefactor, Rectangle = rect };
                    } else { //Star is elongated
                        var eccentricity = CalculateEccentricity(rect.Width, rect.Height);
                        //Discard highly elliptical shapes.
                        if (eccentricity > 0.8) {
                            continue;
                        }
                        s = new Star { Position = new Point(centerPoint.X * (float)state._inverseResizefactor, centerPoint.Y * (float)state._inverseResizefactor), Radius = Math.Max(rect.Width, rect.Height) / 2, Rectangle = rect };
                    }

                    if (StandsOutFromBackground(s, state._iarr.FlatArray, state.imageProperties.Width, largeRect, minimumNumberOfPixels, valueCounts.Span)) {
                        s.Calculate(state._iarr.FlatArray, state.imageProperties.Width, largeRect);
                        //It's a local maximum, and has enough bright pixels, so likely to be a star.
                        if (s.Position.X > (s.Rectangle.X + 1) && s.Position.Y > (s.Rectangle.Y + 1) && s.Position.X < (s.Rectangle.X + s.Rectangle.Width - 2) && s.Position.Y < (s.Rectangle.Y + s.Rectangle.Height - 2)) {
                            // Only add star when centroid is not touching the rectangle edges
                            sumRadius += s.Radius;
                            sumSquares += s.Radius * s.Radius;
                            starList.Add(s);
                        }
                    }
                }

                // No stars could be found. Return.
                if (starList.Count == 0) {
                    return new List<DetectedStar>();
                }

                //Now that we have a properly filtered star list, let's compute stats and further filter out from the mean
                if (starList.Count > 0) {
                    double avg = sumRadius / starList.Count;
                    double stdev = Math.Sqrt((sumSquares - (starList.Count * avg * avg)) / starList.Count);
                    if (p.Sensitivity != StarSensitivityEnum.Highest) {
                        starList = starList.Where(s => s.Radius <= avg + (1.5 * stdev) && s.Radius >= avg - (1.5 * stdev)).ToList<Star>();
                    } else {
                        //More sensitivity means getting fainter and smaller stars, and maybe some noise, skewing the distribution towards low radius. Let's be more permissive towards the large star end.
                        starList = starList.Where(s => s.Radius <= avg + (2 * stdev) && s.Radius >= avg - (1.5 * stdev)).ToList<Star>();
                    }
                }

                // Ensure we provide the list of detected stars, even if NumberOfAF stars is used
                detectedStars = starList.Count;

                //We are performing AF with only a limited number of stars
                if (p.NumberOfAFStars > 0) {
                    //First AF exposure, let's find the brightest star positions and store them
                    if (starList.Count != 0 && (p.MatchStarPositions == null || p.MatchStarPositions.Count == 0)) {
                        if (starList.Count <= p.NumberOfAFStars) {
                            result.BrightestStarPositions = starList.ConvertAll(s => s.Position);
                        } else {
                            starList = starList.OrderByDescending(s => (s.Radius * 0.3) + (s.MeanBrightness * 0.7)).Take(p.NumberOfAFStars).ToList<Star>();
                            result.BrightestStarPositions = starList.ConvertAll(i => i.Position);
                        }
                        return starList.Select(s => s.ToDetectedStar()).ToList();
                    } else { //find the closest stars to the brightest stars previously identified
                        List<Star> topStars = new List<Star>();
                        p.MatchStarPositions.ForEach(pos => topStars.Add(starList.Aggregate((min, next) => min.Position.DistanceTo(pos) < next.Position.DistanceTo(pos) ? min : next)));
                        return topStars.Select(s => s.ToDetectedStar()).ToList(); ;
                    }
                }
                return starList.Select(s => s.ToDetectedStar()).ToList();
            }
        }

        private static double CalculateEccentricity(double width, double height) {
            var x = Math.Max(width, height);
            var y = Math.Min(width, height);
            double focus = Math.Sqrt(Math.Pow(x, 2) - Math.Pow(y, 2));
            return focus / x;
        }

        /// <summary>
        /// Determines brightness and local background of the star and checks if it has enough pixels that are clearly brighter
        /// </summary>
        internal static bool StandsOutFromBackground(Star s, ushort[] image, int imageWidth, Rectangle largeRect, int minimumNumberOfPixels, Span<int> valueCounts) {
            using var buffer = new ScratchBuffer<ushort>(2 * largeRect.Width * largeRect.Height);
            var starRect = Rectangle.Intersect(s.Rectangle, largeRect);

            var starPixels = buffer.Span;
            var starPixelCount = 0;
            var radiusSq = Math.Pow(s.Radius, 2);
            for (var y = starRect.Top; y < starRect.Bottom; y++) {
                var row = image.AsSpan(starRect.X + (imageWidth * y), starRect.Width);
                double dy = (double)y - s.Position.Y;
                var distSqY = dy * dy;

                // The pixels of a row within the radius lie next to each other
                var start = 0;
                while (start < row.Length && IsOutside(starRect.X + start)) {
                    start++;
                }

                var stop = row.Length;
                while (stop > start && IsOutside(starRect.X + stop - 1)) {
                    stop--;
                }

                row[start..stop].CopyTo(starPixels[starPixelCount..]);
                starPixelCount += stop - start;

                bool IsOutside(int x) {
                    double dx = (double)x - s.Position.X;
                    return (dx * dx) + distSqY > radiusSq;
                }
            }

            if (starPixelCount <= minimumNumberOfPixels) {
                return false;
            }

            starPixels = starPixels[..starPixelCount];

            // The large rectangle without the small rectangle directly surrounding the star provides the local background
            var backgroundPixels = buffer.Span[starPixelCount..];
            var backgroundPixelCount = 0;
            for (var y = largeRect.Top; y < largeRect.Bottom; y++) {
                var row = image.AsSpan(largeRect.X + (imageWidth * y), largeRect.Width);
                if (y < starRect.Top || y >= starRect.Bottom) {
                    row.CopyTo(backgroundPixels[backgroundPixelCount..]);
                    backgroundPixelCount += row.Length;
                } else {
                    var left = row[..(starRect.Left - largeRect.Left)];
                    var right = row[(starRect.Right - largeRect.Left)..];
                    left.CopyTo(backgroundPixels[backgroundPixelCount..]);
                    right.CopyTo(backgroundPixels[(backgroundPixelCount + left.Length)..]);
                    backgroundPixelCount += left.Length + right.Length;
                }
            }

            if (backgroundPixelCount == 0) {
                return false;
            }

            var (background, sigma) = EstimateBackground(backgroundPixels[..backgroundPixelCount], backgroundPixels[backgroundPixelCount..], valueCounts);

            var starPixelSum = 0L;
            ushort maxPixelValue = 0;
            foreach (var pixelValue in starPixels) {
                starPixelSum += pixelValue;
                maxPixelValue = Math.Max(maxPixelValue, pixelValue);
            }

            s.MeanBrightness = (double)starPixelSum / starPixelCount;
            s.MaxPixelValue = maxPixelValue;
            s.SurroundingMean = background;

            if (s.MeanBrightness < background + Math.Min(0.1 * background, sigma)) {
                return false;
            }

            var limit = background + (1.5 * sigma);
            var brightPixelCount = 0;
            foreach (var pixelValue in starPixels) {
                if (pixelValue > limit) {
                    brightPixelCount++;
                }
            }

            return brightPixelCount > minimumNumberOfPixels;
        }

        /// <param name="pixelValues">Background pixels. Their order can change.</param>
        /// <param name="scratch">Memory of at least the same length</param>
        /// <param name="counts">Memory for the number of pixels per value. Pixels with a larger range of values are sorted.</param>
        internal static (double Background, double Sigma) EstimateBackground(Span<ushort> pixelValues, Span<ushort> scratch, Span<int> counts) {
            if (pixelValues.Length == 0) {
                return (0d, 0d);
            }

            var (min, max) = GetValueRange(pixelValues);
            var valueRange = max - min + 1;

            // Counting visits every value of the range. It is faster than sorting up to a range of about twice the number of pixels.
            // The lower limit keeps the counts small for CPUs with small caches.
            if (valueRange <= Math.Min(counts.Length, pixelValues.Length)) {
                return EstimateBackground(new CountedPixels(pixelValues, min, counts[..valueRange]));
            }

            RadixSort(pixelValues, scratch);
            return EstimateBackground(new SortedPixels(pixelValues));
        }

        private static (double Background, double Sigma) EstimateBackground<T>(T pixels) where T : struct, IBackgroundPixels, allows ref struct {
            // Robust local sky estimate from a sigma-clipped median. Sigma clipping is standard
            // practice for astronomical background estimation in the presence of source pixels
            // and outliers; see the Astropy CCD Reduction Guide:
            // https://www.astropy.org/ccd-reduction-and-photometry-guide/
            const int maxIterations = 3;
            const double sigmaThreshold = 3d;

            for (var iteration = 0; iteration < maxIterations && pixels.Count > 1; iteration++) {
                var median = GetMedian(pixels);
                var mad = GetMedianAbsoluteDeviation(pixels, median);
                var sigma = mad > 0 ? 1.4826d * mad : GetStandardDeviation(pixels, median);
                if (sigma <= 0) {
                    return (median, 0d);
                }

                var previousCount = pixels.Count;
                pixels.Clip(median, sigmaThreshold * sigma);
                if (pixels.Count == previousCount) {
                    return (median, sigma);
                }
            }

            var finalMedian = GetMedian(pixels);
            return (finalMedian, GetStandardDeviation(pixels, finalMedian));
        }

        private static double GetMedian<T>(T pixels) where T : struct, IBackgroundPixels, allows ref struct {
            var middle = pixels.Count / 2;
            if (pixels.Count % 2 == 0) {
                return (pixels.GetValue(middle - 1) + pixels.GetValue(middle)) / 2d;
            }

            return pixels.GetValue(middle);
        }

        private static double GetMedianAbsoluteDeviation<T>(T pixels, double median) where T : struct, IBackgroundPixels, allows ref struct {
            var middle = pixels.Count / 2;
            if (pixels.Count % 2 == 0) {
                return (pixels.GetDeviation(median, middle - 1) + pixels.GetDeviation(median, middle)) / 2d;
            }

            return pixels.GetDeviation(median, middle);
        }

        private static double GetStandardDeviation<T>(T pixels, double median) where T : struct, IBackgroundPixels, allows ref struct {
            // The median is a multiple of 0.5, so the sum of the squares is exact with integers
            return Math.Sqrt(pixels.GetSquaredDeviations((int)(2 * median)) / 4d / pixels.Count);
        }

        // Vector operations are slow calls until a method is optimized, which would affect the first frames
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static (ushort Min, ushort Max) GetValueRange(ReadOnlySpan<ushort> values) {
            var min = ushort.MaxValue;
            var max = ushort.MinValue;
            var vMin = Vector128<ushort>.AllBitsSet;
            var vMax = Vector128<ushort>.Zero;
            for (; values.Length >= Vector128<ushort>.Count; values = values[Vector128<ushort>.Count..]) {
                var vValues = Vector128.Create(values);
                vMin = Vector128.Min(vMin, vValues);
                vMax = Vector128.Max(vMax, vValues);
            }

            foreach (var value in values) {
                min = Math.Min(min, value);
                max = Math.Max(max, value);
            }

            for (var i = 0; i < Vector128<ushort>.Count; i++) {
                min = Math.Min(min, vMin[i]);
                max = Math.Max(max, vMax[i]);
            }

            return (min, max);
        }

        private static void RadixSort(Span<ushort> values, Span<ushort> scratch) {
            Span<int> lowOffsets = stackalloc int[256];
            Span<int> highOffsets = stackalloc int[256];
            lowOffsets.Clear();
            highOffsets.Clear();
            foreach (var value in values) {
                lowOffsets[(byte)value]++;
                highOffsets[value >> 8]++;
            }

            int lowOffset = 0, highOffset = 0;
            for (var i = 0; i < 256; i++) {
                (lowOffsets[i], lowOffset) = (lowOffset, lowOffset + lowOffsets[i]);
                (highOffsets[i], highOffset) = (highOffset, highOffset + highOffsets[i]);
            }

            scratch = scratch[..values.Length];
            foreach (var value in values) {
                scratch[lowOffsets[(byte)value]++] = value;
            }

            foreach (var value in scratch) {
                values[highOffsets[value >> 8]++] = value;
            }
        }

        /// <summary>
        /// Order statistics of the pixels around a star
        /// </summary>
        private interface IBackgroundPixels {
            int Count { get; }

            /// <summary>
            /// Value at the given index of the ascending values
            /// </summary>
            int GetValue(int index);

            /// <summary>
            /// Value at the given index of the ascending absolute deviations from the median
            /// </summary>
            double GetDeviation(double median, int index);

            /// <summary>
            /// Four times the sum of the squared deviations from the median
            /// </summary>
            long GetSquaredDeviations(int doubledMedian);

            /// <summary>
            /// Removes all pixels that are further away from the median than the limit
            /// </summary>
            void Clip(double median, double limit);
        }

        private ref struct SortedPixels(ReadOnlySpan<ushort> values) : IBackgroundPixels {
            private ReadOnlySpan<ushort> values = values;

            public readonly int Count => values.Length;

            public readonly int GetValue(int index) {
                return values[index];
            }

            public readonly double GetDeviation(double median, int index) {
                // The values up to this deviation are a range around the median, so its start can be found with a binary search
                var low = 0;
                var high = values.Length - index - 1;
                while (low < high) {
                    var start = (low + high) / 2;
                    if (median - values[start] > values[start + index + 1] - median) {
                        low = start + 1;
                    } else {
                        high = start;
                    }
                }

                return Math.Max(median - values[low], values[low + index] - median);
            }

            public readonly long GetSquaredDeviations(int doubledMedian) {
                var sum = 0L;
                foreach (var value in values) {
                    long delta = (2 * value) - doubledMedian;
                    sum += delta * delta;
                }

                return sum;
            }

            public void Clip(double median, double limit) {
                var start = 0;
                while (median - values[start] > limit) {
                    start++;
                }

                var end = values.Length;
                while (values[end - 1] - median > limit) {
                    end--;
                }

                values = values[start..end];
            }
        }

        /// <summary>
        /// Number of pixels for each value from low to high. Much faster than sorting when many pixels share a small range of values.
        /// </summary>
        private ref struct CountedPixels : IBackgroundPixels {
            private readonly ReadOnlySpan<int> counts;
            private readonly int min;
            private int low;
            private int high;

            public CountedPixels(ReadOnlySpan<ushort> values, int min, Span<int> counts) {
                counts.Clear();
                foreach (var value in values) {
                    counts[value - min]++;
                }

                this.counts = counts;
                this.min = min;
                high = counts.Length - 1;
                Count = values.Length;
            }

            public int Count { get; private set; }

            public readonly int GetValue(int index) {
                var value = low;
                for (var pixelCount = counts[value]; pixelCount <= index; pixelCount += counts[value]) {
                    value++;
                }

                return min + value;
            }

            public readonly double GetDeviation(double median, int index) {
                // Goes in both directions from the median. A value that equals the median must not count twice.
                var below = (int)Math.Floor(median) - min;
                var above = (int)Math.Ceiling(median) - min;
                var pixelCount = below == above ? -counts[below] : 0;
                while (true) {
                    pixelCount += below >= low ? counts[below] : 0;
                    pixelCount += above <= high ? counts[above] : 0;
                    if (pixelCount > index) {
                        return min + above - median;
                    }

                    below--;
                    above++;
                }
            }

            public readonly long GetSquaredDeviations(int doubledMedian) {
                var sum = 0L;
                for (var value = low; value <= high; value++) {
                    long delta = (2 * (min + value)) - doubledMedian;
                    sum += delta * delta * counts[value];
                }

                return sum;
            }

            public void Clip(double median, double limit) {
                while (median - (min + low) > limit) {
                    Count -= counts[low++];
                }

                while (min + high - median > limit) {
                    Count -= counts[high--];
                }
            }
        }

        private static BlobCounter DetectStructures(Bitmap bmp, CancellationToken token) {
            using (MyStopWatch.Measure()) {
                /* detect structures */
                BlobCounter blobCounter = new BlobCounter();
                blobCounter.ProcessImage(bmp);

                token.ThrowIfCancellationRequested();

                return blobCounter;
            }
        }

        private static void PrepareForStructureDetection(Bitmap bmp, StarDetectionParams p, CancellationToken token) {
            using (MyStopWatch.Measure()) {
                using (MyStopWatch.Measure("PrepareForStructureDetection - CannyEdge")) {
                    if (p.NoiseReduction == NoiseReductionEnum.None || p.NoiseReduction == NoiseReductionEnum.Median) {
                        //Still need to apply Gaussian blur, using normal Canny
                        new CannyEdgeDetector(10, 80).ApplyInPlace(bmp);
                    } else {
                        //Gaussian blur already applied, using no-blur Canny
                        new NoBlurCannyEdgeDetector(10, 80).ApplyInPlace(bmp);
                    }
                }

                token.ThrowIfCancellationRequested();
                using (MyStopWatch.Measure("PrepareForStructureDetection - SISThreshold")) {
                    new SISThreshold().ApplyInPlace(bmp);
                }

                token.ThrowIfCancellationRequested();
                using (MyStopWatch.Measure("PrepareForStructureDetection - BinaryDilation3x3")) {
                    new BinaryDilation3x3().ApplyInPlace(bmp);
                }
                token.ThrowIfCancellationRequested();
            }
        }

        private static Bitmap ReduceNoise(Bitmap bitmapToAnalyze, StarDetectionParams p) {
            using (MyStopWatch.Measure()) {
                if (bitmapToAnalyze.Width > _maxWidth) {
                    Bitmap bmp;
                    switch (p.NoiseReduction) {
                        case NoiseReductionEnum.High:
                            bmp = new FastGaussianBlur(bitmapToAnalyze).Process(2);
                            break;

                        case NoiseReductionEnum.Highest:
                            bmp = new FastGaussianBlur(bitmapToAnalyze).Process(3);
                            break;

                        case NoiseReductionEnum.Median:
                            bmp = new Median().Apply(bitmapToAnalyze);
                            break;

                        default:
                            bmp = new FastGaussianBlur(bitmapToAnalyze).Process(1);
                            break;
                    }
                    bitmapToAnalyze.Dispose();
                    bitmapToAnalyze = bmp;
                }
                return bitmapToAnalyze;
            }
        }

        public IStarDetectionAnalysis CreateAnalysis() {
            return new StarDetectionAnalysis();
        }

        public void UpdateAnalysis(IStarDetectionAnalysis analysis, StarDetectionParams p, StarDetectionResult result) {
            analysis.HFR = result.AverageHFR;
            analysis.FWHM = result.AverageFWHM;
            analysis.Eccentricity = result.AverageEccentricity;
            analysis.HFRStDev = result.HFRStdDev;
            analysis.HFRUnit = StarMeasurementUnit.Pixels;
            analysis.FWHMUnit = StarMeasurementUnit.Pixels;
            analysis.HFRStDevUnit = StarMeasurementUnit.Pixels;
            analysis.DetectedStars = result.DetectedStars;
            analysis.StarList = result.StarList;
        }
    }
}