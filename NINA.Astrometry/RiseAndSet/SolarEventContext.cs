#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Astrometry.Body;
using System;
using System.Collections.Generic;

namespace NINA.Astrometry.RiseAndSet {
    // Scoped to one complete night: exact samples and extrema can be shared by the four
    // solar thresholds without retaining stale observer or Earth-rotation data between calls.
    internal sealed class SolarEventContext(double latitude, double longitude, double elevation) {
        private readonly Dictionary<DateTime, Sun> samples = new();
        internal Dictionary<(DateTime Start, DateTime End, bool Minimum), DateTime> Extrema { get; } = new();

        internal Sun GetBody(DateTime time) {
            if (!samples.TryGetValue(time, out var sun)) {
                sun = new Sun(time, latitude, longitude, elevation);
                sun.Calculate();
                samples.Add(time, sun);
            }
            return sun;
        }
    }
}
