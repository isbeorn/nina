#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Model;
using OxyPlot;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Media.Imaging;

namespace NINA.Astrometry.Interfaces {
    public interface IDeepSkyObject : INotifyPropertyChanged {
        string Id { get; set; }
        string Name { get; set; }
        string NameAsAscii { get; }
        Coordinates Coordinates { get; set; }
        Coordinates CoordinatesAt(DateTime at);
        SiderealShiftTrackingRate ShiftTrackingRate { get; }
        SiderealShiftTrackingRate ShiftTrackingRateAt(DateTime at);
        string DSOType { get; set; }
        string Constellation { get; set; }
        double? Magnitude { get; set; }
        Angle PositionAngle { get; set; }
        double? SizeMin { get; set; }
        double? Size { get; set; }
        double? SurfaceBrightness { get; set; }

        [Obsolete("Use RotationPositionAngle instead")]
        double Rotation { get; set; }
        double RotationPositionAngle { get; set; }
        DataPoint MaxAltitude { get; }
        List<DataPoint> Altitudes { get; }
        List<DataPoint> Horizon { get; }
        List<string> AlsoKnownAs { get; set; }
        bool DoesTransitSouth { get; }
        BitmapSource Image { get; }

        void SetDateAndPosition(DateTime start, double latitude, double longitude);
        void SetCustomHorizon(CustomHorizon customHorizon);
    }
}
