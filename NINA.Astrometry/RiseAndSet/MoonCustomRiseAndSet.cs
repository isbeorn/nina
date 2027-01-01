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
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NINA.Astrometry.RiseAndSet {
    public class MoonCustomRiseAndSet : RiseAndSetEvent {

        [Obsolete("Use method with elevation parameter instead")]
        public MoonCustomRiseAndSet(DateTime date, double latitude, double longitude, double moonAltitude) : this(date, latitude, longitude, elevation: 0, moonAltitude) { }
        public MoonCustomRiseAndSet(DateTime date, double latitude, double longitude, double elevation, double moonAltitude) : base(date, latitude, longitude, elevation) {
            MoonAltitude = moonAltitude;
        }

        public double MoonAltitude { get; }

        protected override double AdjustAltitude(BasicBody body) {
            return body.Altitude - MoonAltitude;
        }

        protected override BasicBody GetBody(DateTime date) {
            return new Moon(date, Latitude, Longitude, Elevation);
        }
    }
}
