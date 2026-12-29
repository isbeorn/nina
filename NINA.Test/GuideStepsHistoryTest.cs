#region "copyright"
/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors 

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/
#endregion "copyright"
using NINA.Equipment.Equipment.MyGuider;
using NINA.Equipment.Equipment.MyGuider.PHD2;
using NINA.Core.Enum;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NINA.Core.Interfaces;
using NINA.Core.Model;
using NINA.Equipment.Equipment;
using NINA.Equipment.Equipment.MyGuider.PHD2.PhdEvents;
using FluentAssertions;
using Moq;
using NUnit.Framework.Legacy;

namespace NINA.Test {

    [TestFixture]
    public class GuideStepsHistoryTest {

        [Test]
        public void GuideStepsHistory_ConstructorTest() {
            var historySize = 100;
            GuideStepsHistory gsh = new GuideStepsHistory(historySize, GuiderScaleEnum.PIXELS, 4);

            Assert.That(gsh.HistorySize, Is.EqualTo(historySize));
            Assert.That(gsh.PixelScale, Is.EqualTo(1));
            Assert.That(gsh.Scale, Is.EqualTo(GuiderScaleEnum.PIXELS));
            Assert.That(gsh.GuideSteps.Count(), Is.EqualTo(0));
            Assert.That(gsh.RMS.Scale, Is.EqualTo(1));
            Assert.That(gsh.RMS.RA, Is.EqualTo(0));
            Assert.That(gsh.RMS.Dec, Is.EqualTo(0));
            Assert.That(gsh.RMS.Total, Is.EqualTo(0));
        }

        [Test]
        public void GuideStepsHistory_OnlyKeepsStepsThatCanBeShown() {
            var history = new GuideStepsHistory(50, GuiderScaleEnum.PIXELS, 4);

            for (var i = 0; i < 1000; i++) {
                history.AddGuideStep(new PhdEventGuideStep() { RADistanceRaw = i });
            }
            history.HistorySize = 1000;

            history.GuideSteps.Count().Should().Be(400);
            history.GuideSteps.Last().RADistanceRaw.Should().Be(-999);
        }

        [Test]
        public void GuideStepsHistory_AddPHDDataPointsTest() {
            var historySize = 100;
            GuideStepsHistory gsh = new GuideStepsHistory(historySize, GuiderScaleEnum.PIXELS, 4);

            IGuideStep step1 = new PhdEventGuideStep() {
                RADistanceRaw = -25,
                DECDistanceRaw = -36
            };

            IGuideStep step2 = new PhdEventGuideStep() {
                RADistanceRaw = -625,
                DECDistanceRaw = -1296
            };

            IGuideStep step3 = new PhdEventGuideStep() {
                RADistanceRaw = -25,
                DECDistanceRaw = -36
            };

            IGuideStep step4 = new PhdEventGuideStep() {
                RADistanceRaw = -625,
                DECDistanceRaw = -1296
            };

            gsh.AddGuideStep(step1);
            gsh.AddGuideStep(step2);
            gsh.AddGuideStep(step3);
            gsh.AddGuideStep(step4);

            Assert.That(gsh.RMS.RA, Is.EqualTo(300));
            Assert.That(gsh.RMS.Dec, Is.EqualTo(630));
            var total = Math.Sqrt((Math.Pow(300, 2) + Math.Pow(630, 2)));
            Assert.That(gsh.RMS.Total, Is.EqualTo(total));
        }

        [Test]
        public void GuideStepsHistory_AddPHDDataPointsScaledTest() {
            var historySize = 100;
            var scale = 1.59;

            GuideStepsHistory gsh = new GuideStepsHistory(historySize, GuiderScaleEnum.ARCSECONDS, 4);
            gsh.PixelScale = scale;

            IGuideStep step1 = new PhdEventGuideStep() {
                RADistanceRaw = -25,
                DECDistanceRaw = -36
            };

            IGuideStep step2 = new PhdEventGuideStep() {
                RADistanceRaw = -625,
                DECDistanceRaw = -1296
            };

            IGuideStep step3 = new PhdEventGuideStep() {
                RADistanceRaw = -25,
                DECDistanceRaw = -36
            };

            IGuideStep step4 = new PhdEventGuideStep() {
                RADistanceRaw = -625,
                DECDistanceRaw = -1296
            };

            gsh.AddGuideStep(step1);
            gsh.AddGuideStep(step2);
            gsh.AddGuideStep(step3);
            gsh.AddGuideStep(step4);

            Assert.That(gsh.RMS.RA, Is.EqualTo(300));
            Assert.That(gsh.RMS.Dec, Is.EqualTo(630));
            var total = Math.Sqrt((Math.Pow(300, 2) + Math.Pow(630, 2)));
            Assert.That(gsh.RMS.Total, Is.EqualTo(total));
        }

        [Test]
        public void GuideStepsHistory_PHD2GuideStep_PreservesStarMetricsThroughResizeAndScaleChanges() {
            GuideStepsHistory history = new GuideStepsHistory(2, GuiderScaleEnum.PIXELS, 4);
            history.AddGuideStep(new PhdEventGuideStep {
                RADistanceRaw = 1,
                DECDistanceRaw = 2,
                StarMass = 1234.5,
                SNR = 27.25
            });
            history.AddGuideStep(new PhdEventGuideStep { StarMass = 900, SNR = 20 });
            history.AddGuideStep(new PhdEventGuideStep { StarMass = 800, SNR = 15 });

            history.GuideSteps.Select(step => step.StarMass).Should().Equal(900, 800);
            history.GuideSteps.Select(step => step.SNR).Should().Equal(20, 15);

            history.HistorySize = 3;
            history.PixelScale = 2;
            history.Scale = GuiderScaleEnum.ARCSECONDS;

            history.GuideSteps.Select(step => step.StarMass).Should().Equal(1234.5, 900, 800);
            history.GuideSteps.Select(step => step.SNR).Should().Equal(27.25, 20, 15);
        }

        [Test]
        public void GuideStepsHistory_NonPHD2AndDitherSteps_UseNaNForStarMetrics() {
            GuideStepsHistory history = new GuideStepsHistory(3, GuiderScaleEnum.PIXELS, 4);
            Mock<IGuideStep> genericStep = new Mock<IGuideStep>();

            history.AddGuideStep(genericStep.Object);
            history.AddDitherIndicator();

            history.GuideSteps.Should().OnlyContain(step => double.IsNaN(step.StarMass) && double.IsNaN(step.SNR));
        }

        [Test]
        public void GuideStepsHistory_ClearTest() {
            var historySize = 100;
            var scale = 1.59;

            GuideStepsHistory gsh = new GuideStepsHistory(historySize, GuiderScaleEnum.ARCSECONDS, 4);
            gsh.PixelScale = scale;

            IGuideStep step1 = new PhdEventGuideStep() {
                RADistanceRaw = -25,
                DECDistanceRaw = -36
            };

            IGuideStep step2 = new PhdEventGuideStep() {
                RADistanceRaw = -625,
                DECDistanceRaw = -1296
            };

            IGuideStep step3 = new PhdEventGuideStep() {
                RADistanceRaw = -25,
                DECDistanceRaw = -36
            };

            IGuideStep step4 = new PhdEventGuideStep() {
                RADistanceRaw = -625,
                DECDistanceRaw = -1296
            };

            gsh.AddGuideStep(step1);
            gsh.AddGuideStep(step2);
            gsh.AddGuideStep(step3);
            gsh.AddGuideStep(step4);

            gsh.Clear();

            Assert.That(gsh.GuideSteps.Count(), Is.EqualTo(0));
            Assert.That(gsh.RMS.RA, Is.EqualTo(0));
            Assert.That(gsh.RMS.Dec, Is.EqualTo(0));
            Assert.That(gsh.RMS.Total, Is.EqualTo(0));
        }

        public static List<IGuideStep> steps = new List<IGuideStep>();

        [Test]
        public void GuideStepsHistory_HistorySize_AddMoreThanSizeTest() {
            var historySize = 5;
            GuideStepsHistory gsh = new GuideStepsHistory(historySize, GuiderScaleEnum.PIXELS, 4);

            IGuideStep step1 = new PhdEventGuideStep() {
                RADistanceRaw = -1,
                DECDistanceRaw = -1
            };

            IGuideStep step2 = new PhdEventGuideStep() {
                RADistanceRaw = -2,
                DECDistanceRaw = -2
            };

            IGuideStep step3 = new PhdEventGuideStep() {
                RADistanceRaw = -3,
                DECDistanceRaw = -3
            };

            IGuideStep step4 = new PhdEventGuideStep() {
                RADistanceRaw = -4,
                DECDistanceRaw = -4
            };

            IGuideStep step5 = new PhdEventGuideStep() {
                RADistanceRaw = -5,
                DECDistanceRaw = -5
            };

            IGuideStep step6 = new PhdEventGuideStep() {
                RADistanceRaw = -6,
                DECDistanceRaw = -6
            };

            gsh.AddGuideStep(step1);
            gsh.AddGuideStep(step2);
            gsh.AddGuideStep(step3);
            gsh.AddGuideStep(step4);
            gsh.AddGuideStep(step5);
            gsh.AddGuideStep(step6);

            Assert.That(gsh.GuideSteps.ElementAt(0).RADistanceRaw, Is.EqualTo(step2.RADistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(1).RADistanceRaw, Is.EqualTo(step3.RADistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(2).RADistanceRaw, Is.EqualTo(step4.RADistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(3).RADistanceRaw, Is.EqualTo(step5.RADistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(4).RADistanceRaw, Is.EqualTo(step6.RADistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(0).DECDistanceRaw, Is.EqualTo(step2.DECDistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(1).DECDistanceRaw, Is.EqualTo(step3.DECDistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(2).DECDistanceRaw, Is.EqualTo(step4.DECDistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(3).DECDistanceRaw, Is.EqualTo(step5.DECDistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(4).DECDistanceRaw, Is.EqualTo(step6.DECDistanceRaw));
        }

        [Test]
        public void GuideStepsHistory_HistorySize_ResizeTest() {
            var historySize = 5;
            GuideStepsHistory gsh = new GuideStepsHistory(historySize, GuiderScaleEnum.PIXELS, 4);

            IGuideStep step1 = new PhdEventGuideStep() {
                RADistanceRaw = -1,
                DECDistanceRaw = -1
            };

            IGuideStep step2 = new PhdEventGuideStep() {
                RADistanceRaw = -2,
                DECDistanceRaw = -2
            };

            IGuideStep step3 = new PhdEventGuideStep() {
                RADistanceRaw = -3,
                DECDistanceRaw = -3
            };

            IGuideStep step4 = new PhdEventGuideStep() {
                RADistanceRaw = -4,
                DECDistanceRaw = -4
            };

            IGuideStep step5 = new PhdEventGuideStep() {
                RADistanceRaw = -5,
                DECDistanceRaw = -5
            };

            IGuideStep step6 = new PhdEventGuideStep() {
                RADistanceRaw = -6,
                DECDistanceRaw = -6
            };

            gsh.AddGuideStep(step1);
            gsh.AddGuideStep(step2);
            gsh.AddGuideStep(step3);
            gsh.AddGuideStep(step4);
            gsh.AddGuideStep(step5);
            gsh.AddGuideStep(step6);

            gsh.HistorySize = 10;

            Assert.That(gsh.GuideSteps.ElementAt(0).RADistanceRaw, Is.EqualTo(step1.RADistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(1).RADistanceRaw, Is.EqualTo(step2.RADistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(2).RADistanceRaw, Is.EqualTo(step3.RADistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(3).RADistanceRaw, Is.EqualTo(step4.RADistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(4).RADistanceRaw, Is.EqualTo(step5.RADistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(5).RADistanceRaw, Is.EqualTo(step6.RADistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(0).DECDistanceRaw, Is.EqualTo(step1.DECDistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(1).DECDistanceRaw, Is.EqualTo(step2.DECDistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(2).DECDistanceRaw, Is.EqualTo(step3.DECDistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(3).DECDistanceRaw, Is.EqualTo(step4.DECDistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(4).DECDistanceRaw, Is.EqualTo(step5.DECDistanceRaw));
            Assert.That(gsh.GuideSteps.ElementAt(5).DECDistanceRaw, Is.EqualTo(step6.DECDistanceRaw));
        }

        [Test]
        public void GuideStepsHistory_MaxDurationY_CalculateTest() {
            var historySize = 100;
            GuideStepsHistory gsh = new GuideStepsHistory(historySize, GuiderScaleEnum.PIXELS, 4);

            IGuideStep step1 = new PhdEventGuideStep() {
                RADuration = -1,
                DECDuration = -1
            };

            IGuideStep step2 = new PhdEventGuideStep() {
                RADuration = -2,
                DECDuration = -2
            };

            IGuideStep step3 = new PhdEventGuideStep() {
                RADuration = -3,
                DECDuration = -3
            };

            IGuideStep step4 = new PhdEventGuideStep() {
                RADuration = -4,
                DECDuration = -4
            };

            IGuideStep step5 = new PhdEventGuideStep() {
                RADuration = -5,
                DECDuration = -5
            };

            IGuideStep step6 = new PhdEventGuideStep() {
                RADuration = -6,
                DECDuration = -6
            };

            gsh.AddGuideStep(step1);
            gsh.AddGuideStep(step2);
            gsh.AddGuideStep(step3);
            gsh.AddGuideStep(step4);
            gsh.AddGuideStep(step5);
            gsh.AddGuideStep(step6);

            Assert.That(gsh.MaxDurationY, Is.EqualTo(6));
            Assert.That(gsh.MinDurationY, Is.EqualTo(-6));
        }

        [Test]
        public void GuideStepsHistory_MaxDurationY_CalculateWhenMoreThanHistoryTest() {
            var historySize = 3;
            GuideStepsHistory gsh = new GuideStepsHistory(historySize, GuiderScaleEnum.PIXELS, 4);

            IGuideStep step1 = new PhdEventGuideStep() {
                RADuration = -10,
                DECDuration = -10
            };

            IGuideStep step2 = new PhdEventGuideStep() {
                RADuration = -20,
                DECDuration = -20
            };

            IGuideStep step3 = new PhdEventGuideStep() {
                RADuration = -3,
                DECDuration = -3
            };

            IGuideStep step4 = new PhdEventGuideStep() {
                RADuration = -4,
                DECDuration = -4
            };

            IGuideStep step5 = new PhdEventGuideStep() {
                RADuration = -5,
                DECDuration = -5
            };

            IGuideStep step6 = new PhdEventGuideStep() {
                RADuration = -6,
                DECDuration = -6
            };

            gsh.AddGuideStep(step1);
            gsh.AddGuideStep(step2);
            gsh.AddGuideStep(step3);
            gsh.AddGuideStep(step4);
            gsh.AddGuideStep(step5);
            gsh.AddGuideStep(step6);

            Assert.That(gsh.MaxDurationY, Is.EqualTo(6));
            Assert.That(gsh.MinDurationY, Is.EqualTo(-6));
        }

        [Test]
        public void GuideStepsHistory_MaxDurationY_CalculateWhenResizedTest() {
            var historySize = 3;
            GuideStepsHistory gsh = new GuideStepsHistory(historySize, GuiderScaleEnum.PIXELS, 4);

            IGuideStep step1 = new PhdEventGuideStep() {
                RADuration = -100,
                DECDuration = -100
            };

            IGuideStep step2 = new PhdEventGuideStep() {
                RADuration = -20,
                DECDuration = -20
            };

            IGuideStep step3 = new PhdEventGuideStep() {
                RADuration = -3,
                DECDuration = -3
            };

            IGuideStep step4 = new PhdEventGuideStep() {
                RADuration = -4,
                DECDuration = -4
            };

            IGuideStep step5 = new PhdEventGuideStep() {
                RADuration = -5,
                DECDuration = -5
            };

            IGuideStep step6 = new PhdEventGuideStep() {
                RADuration = -6,
                DECDuration = -6
            };

            gsh.AddGuideStep(step1);
            gsh.AddGuideStep(step2);
            gsh.AddGuideStep(step3);
            gsh.AddGuideStep(step4);
            gsh.AddGuideStep(step5);
            gsh.AddGuideStep(step6);

            gsh.HistorySize = 100;

            Assert.That(gsh.MaxDurationY, Is.EqualTo(100));
            Assert.That(gsh.MinDurationY, Is.EqualTo(-100));
        }

        [TestCase(1)]
        [TestCase(7)]
        [TestCase(100)]
        public void GuideStepsHistory_RMS_IsExactlyBuiltFromTheLatestSteps(int historySize) {
            var random = new Random(1);
            var gsh = new GuideStepsHistory(historySize, GuiderScaleEnum.PIXELS, 4);
            var steps = new List<PhdEventGuideStep>();
            var expected = new RMS();

            for (int i = 0; i < 450; i++) {
                if (i == 230) {
                    historySize += 3;
                    gsh.HistorySize = historySize;
                    Rebuild();
                }

                var step = new PhdEventGuideStep { RADistanceRaw = random.NextDouble() * 4 - 2, DECDistanceRaw = random.NextDouble() - 0.5 };
                if (steps.Count >= historySize) {
                    expected.RemoveDataPoint(steps[^historySize].RADistanceRaw, steps[^historySize].DECDistanceRaw);
                }

                steps.Add(step);
                expected.AddDataPoint(step.RADistanceRaw, step.DECDistanceRaw);

                ulong changeId = gsh.ChangeId;
                gsh.AddGuideStep(step);
                if (gsh.ChangeId > changeId + 1) {
                    Rebuild();
                }

                gsh.GuideSteps.Select(x => x.RADistanceRaw).Should().Equal(steps.TakeLast(historySize).Select(x => x.RADistanceRaw));
                gsh.RMS.DataPoints.Should().Be(expected.DataPoints);
                gsh.RMS.RA.Should().Be(expected.RA);
                gsh.RMS.Dec.Should().Be(expected.Dec);
                gsh.RMS.Total.Should().Be(expected.Total);
                gsh.RMS.PeakRA.Should().Be(expected.PeakRA);
                gsh.RMS.PeakDec.Should().Be(expected.PeakDec);
            }

            void Rebuild() {
                expected.Clear();
                foreach (var step in steps.TakeLast(historySize)) {
                    expected.AddDataPoint(step.RADistanceRaw, step.DECDistanceRaw);
                }
            }
        }

        [Test]
        public void GuideStepsHistory_RMS_AfterDitherBelongsToTheShownSteps() {
            var gsh = new GuideStepsHistory(100, GuiderScaleEnum.PIXELS, 4);

            for (int i = 0; i < 150; i++) {
                gsh.AddGuideStep(new PhdEventGuideStep { RADistanceRaw = i % 2 == 0 ? 5 : -5 });
            }

            gsh.AddDitherIndicator();

            for (int i = 0; i < 40; i++) {
                gsh.AddGuideStep(new PhdEventGuideStep());
            }

            var shown = gsh.GuideSteps.ToList();
            var distances = shown.Where(step => double.IsNaN(step.Dither)).Select(step => step.RADistanceRaw).ToList();
            double mean = distances.Average();

            shown.Count.Should().Be(100);
            distances.Count.Should().Be(99);
            gsh.RMS.DataPoints.Should().Be(99);
            gsh.RMS.RA.Should().BeApproximately(Math.Sqrt(distances.Average(x => (x - mean) * (x - mean))), 1e-10);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void GuideStepsHistory_RMS_IsAlwaysTheOneOfAFullRebuild(int seed) {
            var random = new Random(seed);
            var gsh = new GuideStepsHistory(20, GuiderScaleEnum.PIXELS, 4);
            var rebuilt = new GuideStepsHistory(20, GuiderScaleEnum.PIXELS, 4);

            for (int i = 0; i < 3000; i++) {
                double ra = random.NextDouble() * 4 - 2;
                double dec = random.NextDouble() - 0.5;
                int size = random.Next(1, 40);
                Action<GuideStepsHistory> change = random.Next(100) switch {
                    < 80 => history => history.AddGuideStep(new PhdEventGuideStep { RADistanceRaw = ra, DECDistanceRaw = dec }),
                    < 96 => history => history.AddDitherIndicator(),
                    96 => history => history.Clear(),
                    97 => history => history.HistorySize = size,
                    98 => history => history.PixelScale = 1 + dec,
                    _ => history => history.Scale = history.Scale == GuiderScaleEnum.PIXELS ? GuiderScaleEnum.ARCSECONDS : GuiderScaleEnum.PIXELS
                };

                change(gsh);
                change(rebuilt);
                rebuilt.HistorySize = rebuilt.HistorySize;

                gsh.GuideSteps.Select(step => (step.RADistanceRaw, step.Dither)).Should().Equal(rebuilt.GuideSteps.Select(step => (step.RADistanceRaw, step.Dither)));
                gsh.RMS.DataPoints.Should().Be(rebuilt.RMS.DataPoints);
                gsh.RMS.RA.Should().BeApproximately(rebuilt.RMS.RA, 1e-6);
                gsh.RMS.Dec.Should().BeApproximately(rebuilt.RMS.Dec, 1e-6);
                gsh.RMS.Total.Should().BeApproximately(rebuilt.RMS.Total, 1e-6);
                gsh.RMS.Scale.Should().Be(rebuilt.RMS.Scale);
            }
        }
    }
}
