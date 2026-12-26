// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
using Moq;
using NINA.Core.Locale;
using NINA.Image.ImageAnalysis;
using NINA.Image.Interfaces;
using NINA.ViewModel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NINA.Test.Image {

    [TestFixture]
    public class TiltMeasurementTest {
        private static DetectedStar Star(float x, float y, double hfd) =>
            new DetectedStar { Position = new Accord.Point(x, y), HFR = hfd / 2 };

        [Test]
        public void UsesFourCornerMediansForTiltAndAllStarsForDenominator() {
            double[] values = { 2.32, 3.80, 2.64, 2.36, 2.44, 2.77, 2.38, 2.52, 2.76 };
            var stars = new List<DetectedStar>();
            for (int i = 0; i < values.Length; i++) {
                for (int j = -1; j <= 1; j++) {
                    stars.Add(Star(5 + (i % 3) * 145 + j, 4 + (i / 3) * 95, values[i] + j * 0.001));
                }
            }
            var result = TiltMeasurement.Measure(stars, 300, 200);
            Assert.That(result.Regions, Is.EqualTo(values));
            Assert.That(result.Stars, Is.EqualTo(27));
            Assert.That(result.MedianHfd, Is.EqualTo(2.52));
            Assert.That(result.TiltHfd, Is.EqualTo(0.44).Within(1e-10));
            Assert.That(result.TiltPercent, Is.EqualTo(100 * 0.44 / 2.52).Within(1e-10));
        }

        [Test]
        public void OffAxisUsesPhysicalCornerDistanceAndMayBeNegative() {
            var stars = Enumerable.Repeat(Star(150, 30, 4), 3)
                .Concat(Enumerable.Repeat(Star(150, 1, 25), 6))
                .Concat(new[] { Star(2, 2, 1), Star(298, 2, 2), Star(2, 58, 4), Star(298, 58, 9) });
            var result = TiltMeasurement.Measure(stars, 300, 60);
            Assert.That(result.OffAxisHfd, Is.EqualTo(-1));
            Assert.That(result.TiltHfd, Is.Null);
        }

        [Test]
        public void RejectsInvalidStarsAndWithholdsSparseRegionalMeasurements() {
            var stars = new[] { Star(0, 0, 2), Star(299, 199, 4), Star(100, 100, 6), Star(150, 100, 8),
                Star(300, 100, 2), Star(123, 200, 2), Star(-1, 100, 2), Star(float.NaN, 1, 2),
                Star(3, 5, double.PositiveInfinity), Star(3, 5, 0), null };
            var result = TiltMeasurement.Measure(stars, 300, 200);
            Assert.That(result.Stars, Is.EqualTo(4));
            Assert.That(result.MedianHfd, Is.EqualTo(5));
            Assert.That(result.Regions, Is.All.Null);
            Assert.That(result.TiltPercent, Is.Null);
            Assert.That(result.OffAxisHfd, Is.Null);
        }

        [Test]
        public void UniformFieldHasZeroTiltEvenAcrossCellBoundaries() {
            var stars = from x in new[] { 0, 100, 200 }
                        from y in new[] { 0, 100, 200 }
                        from offset in new[] { 0, 1, 2 }
                        select Star(x + offset, y, 3);
            var result = TiltMeasurement.Measure(stars, 300, 300);
            Assert.That(result.Regions.All(x => x == 3), Is.True);
            Assert.That(result.TiltPercent, Is.EqualTo(0));
            Assert.That(result.OffAxisHfd, Is.EqualTo(0));
        }

        [TestCase(0.0, "LblTiltGradeNone")]
        [TestCase(4.875, "LblTiltGradeNone")]
        [TestCase(5.0, "LblTiltGradeAlmostNone")]
        [TestCase(9.875, "LblTiltGradeAlmostNone")]
        [TestCase(10.0, "LblTiltGradeMild")]
        [TestCase(15.0, "LblTiltGradeModerate")]
        [TestCase(20.0, "LblTiltGradeSevere")]
        [TestCase(30.0, "LblTiltGradeExtreme")]
        public void FooterNamesTheDetectorAndGradesTheUnroundedSpread(double spread, string gradeKey) {
            var stars = from x in new[] { 5, 50, 95 }
                        from y in new[] { 5, 50, 95 }
                        from offset in new[] { 0, 1, 2 }
                        select Star(x + offset, y, x == 95 && y == 95 ? 100 + spread : 100);
            var measurement = TiltMeasurement.Measure(stars, 100, 100);
            var frame = new Mock<IRenderedImage>();
            frame.SetupGet(image => image.RawImageData).Returns(Mock.Of<IImageData>());

            var footer = ImageControlVM.FormatTilt(measurement, frame.Object, "Sample detector");

            Assert.That(footer, Does.Contain("Sample detector"));
            Assert.That(footer, Does.Contain($"{spread:F0}%, {Loc.Instance[gradeKey]}"));
        }

        [Test]
        public void EmptyExposureHasNoMeasurements() {
            var result = TiltMeasurement.Measure(Array.Empty<DetectedStar>(), 10, 10);
            Assert.That(result.Stars, Is.Zero);
            Assert.That(result.MedianHfd, Is.Null);
            Assert.That(result.TiltPercent, Is.Null);
        }
    }
}
