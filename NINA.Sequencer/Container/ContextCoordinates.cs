#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Astrometry;

namespace NINA.Sequencer.Container {
    public class ContextCoordinates {
        public ContextCoordinates(Coordinates coordinates, double positionAngle, SiderealShiftTrackingRate shiftTrackingRate) {
            this.Coordinates = coordinates;
            this.PositionAngle = positionAngle;
            this.ShiftTrackingRate = shiftTrackingRate;
        }

        public Coordinates Coordinates { get; private set; }
        public double PositionAngle { get; private set; }
        public SiderealShiftTrackingRate ShiftTrackingRate { get; private set; }
    }
}
