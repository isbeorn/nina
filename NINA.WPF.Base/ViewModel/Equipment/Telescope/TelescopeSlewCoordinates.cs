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
using NINA.Equipment.Interfaces;
using NINA.Profile.Interfaces;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.WPF.Base.ViewModel.Equipment.Telescope {
    internal interface ITelescopeSlewCoordinates {
        Coordinates Coordinates { get; }
        TopocentricCoordinates TopocentricCoordinates { get; }
        Epoch EquatorialSystem { get; }
        Task<bool> Slew(CancellationToken ct);
    }

    internal class EquatorialSlewCoordinates : ITelescopeSlewCoordinates {
        private readonly ITelescope telescope;
        public EquatorialSlewCoordinates(ITelescope telescope, IProfileService profileService, Coordinates coordinates, Epoch equatorialSystem) {
            this.telescope = telescope;
            this.Coordinates = coordinates.Transform(EquatorialSystem);
            this.TopocentricCoordinates = coordinates.Transform(Angle.ByDegree(profileService.ActiveProfile.AstrometrySettings.Latitude), Angle.ByDegree(profileService.ActiveProfile.AstrometrySettings.Longitude), profileService.ActiveProfile.AstrometrySettings.Elevation);
            this.EquatorialSystem = equatorialSystem;
        }

        public Coordinates Coordinates { get; private set; }

        public TopocentricCoordinates TopocentricCoordinates { get; private set; }

        public Epoch EquatorialSystem { get; private set; }

        public Task<bool> Slew(CancellationToken ct) {
            return telescope.SlewToCoordinates(Coordinates, ct);
        }
    }

    internal class TopocentricSlewCoordinates : ITelescopeSlewCoordinates {
        private readonly ITelescope telescope;
        public TopocentricSlewCoordinates(ITelescope telescope, TopocentricCoordinates coordinates, Epoch equatorialSystem) {
            this.telescope = telescope;
            this.TopocentricCoordinates = coordinates;
            this.Coordinates = coordinates.Transform(equatorialSystem);
            this.EquatorialSystem = equatorialSystem;
        }

        public TopocentricCoordinates TopocentricCoordinates { get; private set; }

        public Coordinates Coordinates { get; private set; }

        public Epoch EquatorialSystem { get; private set; }

        public Task<bool> Slew(CancellationToken ct) {
            return telescope.SlewToAltAz(TopocentricCoordinates, ct);
        }

    }
}
