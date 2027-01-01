#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Equipment.Utility {

    /// <summary>
    /// Paces the "is the exposure ready" queries to a camera driver. During the exposure the driver is asked every 100 ms and
    /// once more at the expected end. After the expected end the pause starts at 10 ms and grows with the delay of the driver
    /// up to 100 ms again, so that a driver that is slow to report the image is not flooded. A driver that answers from memory
    /// can be asked every 10 ms until the image is there.
    /// </summary>
    internal sealed class ExposurePolling {
        private static readonly TimeSpan shortestPause = TimeSpan.FromMilliseconds(10);
        private static readonly TimeSpan longestPause = TimeSpan.FromMilliseconds(100);

        private readonly long start = Stopwatch.GetTimestamp();
        private readonly TimeSpan exposureTime;
        private readonly TimeSpan longestPauseAfterTheEnd;

        /// <summary>
        /// Create it together with the start of the exposure. An unknown length counts as zero.
        /// </summary>
        public ExposurePolling(double exposureTimeInSeconds, bool growPauseAfterTheEnd = true) {
            longestPauseAfterTheEnd = growPauseAfterTheEnd ? longestPause : shortestPause;
            exposureTime = exposureTimeInSeconds > 0 && exposureTimeInSeconds < TimeSpan.MaxValue.TotalSeconds
                ? TimeSpan.FromSeconds(exposureTimeInSeconds)
                : TimeSpan.Zero;
        }

        public Task Pause(CancellationToken token) {
            return Task.Delay(GetPause(Stopwatch.GetElapsedTime(start), exposureTime, longestPauseAfterTheEnd), token);
        }

        internal static TimeSpan GetPause(TimeSpan elapsed, TimeSpan exposureTime, TimeSpan longestPauseAfterTheEnd) {
            TimeSpan remaining = exposureTime - elapsed;
            bool isExposing = remaining > TimeSpan.Zero;
            TimeSpan pause = isExposing ? remaining : -remaining / 10;
            TimeSpan longest = isExposing ? longestPause : longestPauseAfterTheEnd;

            return TimeSpan.FromTicks(Math.Clamp(pause.Ticks, shortestPause.Ticks, longest.Ticks));
        }
    }
}
