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

namespace NINA.Astrometry {
    public class SiderealShiftTrackingRate {
        public static readonly SiderealShiftTrackingRate Disabled = CreateDisabled();
        public const double SIDEREAL_SEC_PER_SI_SEC = 1.00273791552838d;
        public const double SIDEREAL_RATE = 15.0d * SIDEREAL_SEC_PER_SI_SEC;

        private SiderealShiftTrackingRate(bool enabled, double raDegreesPerHour, double decDegreesPerHour) {
            this.Enabled = enabled;
            this.RADegreesPerHour = raDegreesPerHour;
            this.DecDegreesPerHour = decDegreesPerHour;
        }

        public bool Enabled { get; private set; }
        public double RASecondsPerSiderealSecond => RAArcsecsPerSec / SIDEREAL_RATE;
        public double RADegreesPerHour { get; private set; }
        public double DecDegreesPerHour { get; private set; }
        public double RAArcsecsPerHour => RADegreesPerHour * 3600.0d;
        public double DecArcsecsPerHour => DecDegreesPerHour * 3600.0d;
        public double RAArcsecsPerSec => RADegreesPerHour;
        public double DecArcsecsPerSec => DecDegreesPerHour;

        public static SiderealShiftTrackingRate CreateDisabled() {
            return new SiderealShiftTrackingRate(false, 0.0d, 0.0d);
        }

        public static SiderealShiftTrackingRate Create(double raDegreesPerHour, double decDegreesPerHour) {
            return new SiderealShiftTrackingRate(true, raDegreesPerHour, decDegreesPerHour);
        }

        public static SiderealShiftTrackingRate Create(Coordinates start, Coordinates end, TimeSpan between) {
            // Choose the shortest signed path, with the exactly opposite direction resolved to -180.
            var raDiff = AstroUtil.EuclidianModulus(end.RADegrees - start.RADegrees + 180.0d, 360.0d) - 180.0d;
            var decDiff = end.Dec - start.Dec;
            var hoursDiff = between.TotalSeconds / 3600.0d;
            return new SiderealShiftTrackingRate(true, raDiff / hoursDiff, decDiff / hoursDiff);
        }
    }
}
