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
using NINA.Equipment.Utility;

namespace NINA.Test.Equipment.Camera {

    [TestFixture]
    public class ExposurePollingTest {

        [TestCase(0, 300, 100)]
        [TestCase(299.95, 300, 50)]
        [TestCase(299.999, 300, 10)]
        [TestCase(300, 300, 10)]
        [TestCase(300.1, 300, 10)]
        [TestCase(300.5, 300, 50)]
        [TestCase(301, 300, 100)]
        [TestCase(330, 300, 100)]
        [TestCase(0, 0, 10)]
        [TestCase(0, 0.001, 10)]
        public void GetPause_IsShortOnlyNearTheExpectedEnd(double elapsed, double exposureTime, double expectedMilliseconds) {
            TimeSpan pause = GetPause(elapsed, exposureTime, longestPauseAfterTheEnd: 100);

            pause.TotalMilliseconds.Should().BeApproximately(expectedMilliseconds, 0.001);
        }

        [TestCase(0, 300, 100)]
        [TestCase(299.95, 300, 50)]
        [TestCase(300, 300, 10)]
        [TestCase(301, 300, 10)]
        [TestCase(330, 300, 10)]
        public void GetPause_DriverAnswersFromMemory_StaysShortAfterTheEnd(double elapsed, double exposureTime, double expectedMilliseconds) {
            TimeSpan pause = GetPause(elapsed, exposureTime, longestPauseAfterTheEnd: 10);

            pause.TotalMilliseconds.Should().BeApproximately(expectedMilliseconds, 0.001);
        }

        [TestCase(0)]
        [TestCase(0.05)]
        [TestCase(1)]
        [TestCase(300)]
        public void GetPause_WholeExposure_KeepsTheNumberOfQueriesLow(double exposureTime) {
            const double DriverDelay = 10;
            int beforeEnd = 0;
            int afterEnd = 0;
            double elapsed = 0;

            while (elapsed < exposureTime + DriverDelay) {
                if (elapsed < exposureTime) {
                    beforeEnd++;
                } else {
                    afterEnd++;
                }

                elapsed += GetPause(elapsed, exposureTime, longestPauseAfterTheEnd: 100).TotalSeconds;
            }

            beforeEnd.Should().BeLessThanOrEqualTo((int)Math.Ceiling(exposureTime / 0.1) + 1);
            // Every 100 ms makes 100 queries
            afterEnd.Should().BeLessThanOrEqualTo(100 + 25);
        }

        [TestCase(-1)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.MaxValue)]
        public async Task Pause_UnknownExposureTime_IsShortAtTheStart(double exposureTime) {
            var sut = new ExposurePolling(exposureTime);

            Func<Task> pause = () => sut.Pause(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

            await pause.Should().NotThrowAsync();
        }

        [Test]
        public async Task Pause_Cancelled_Throws() {
            var sut = new ExposurePolling(300);
            using var cts = new CancellationTokenSource();
            Task pause = sut.Pause(cts.Token);

            cts.Cancel();

            Func<Task> act = () => pause;
            await act.Should().ThrowAsync<OperationCanceledException>();
        }

        private static TimeSpan GetPause(double elapsed, double exposureTime, double longestPauseAfterTheEnd) {
            return ExposurePolling.GetPause(
                TimeSpan.FromSeconds(elapsed),
                TimeSpan.FromSeconds(exposureTime),
                TimeSpan.FromMilliseconds(longestPauseAfterTheEnd));
        }
    }
}
