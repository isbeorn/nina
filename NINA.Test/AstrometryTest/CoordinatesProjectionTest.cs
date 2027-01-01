#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using NINA.Astrometry;
using System;
using System.Windows;

namespace NINA.Test.AstrometryTest {

    [TestFixture]
    public class CoordinatesProjectionTest {

        [Test]
        public void XYProjection_ViewportOverload_UsesRequestedProjectionType() {
            Coordinates center = new Coordinates(Angle.ByDegree(40.0), Angle.ByDegree(70.0), Epoch.J2000);
            Coordinates target = new Coordinates(Angle.ByDegree(43.0), Angle.ByDegree(72.0), Epoch.J2000);
            ViewportFoV viewPort = new ViewportFoV(center, 10.0, 2000.0, 1500.0, 17.0);

            Point actual = target.XYProjection(viewPort, Coordinates.ProjectionType.Gnomonic);
            Point expectedGnomonic = target.XYProjection(
                viewPort.CenterCoordinates,
                viewPort.ViewPortCenterPoint,
                viewPort.ArcSecWidth,
                viewPort.ArcSecHeight,
                viewPort.Rotation,
                Coordinates.ProjectionType.Gnomonic);
            Point expectedStereographic = target.XYProjection(
                viewPort.CenterCoordinates,
                viewPort.ViewPortCenterPoint,
                viewPort.ArcSecWidth,
                viewPort.ArcSecHeight,
                viewPort.Rotation,
                Coordinates.ProjectionType.Stereographic);

            actual.X.Should().BeApproximately(expectedGnomonic.X, 1e-9);
            actual.Y.Should().BeApproximately(expectedGnomonic.Y, 1e-9);
            Math.Abs(expectedGnomonic.X - expectedStereographic.X).Should().BeGreaterThan(1e-6);
        }
    }
}
