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
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NINA.Core.Utility {
    public class Measurement {
        private List<Measurement> subMeasurements;
        public Measurement(string name) {
            Name = name;
            StartTime = DateTimeOffset.UtcNow;
            EndTime = DateTimeOffset.UtcNow;
            subMeasurements = new List<Measurement>();
        }

        public Measurement Start() {
            StartTime = DateTimeOffset.UtcNow;
            return this;
        }

        public Measurement Stop() {
            EndTime = DateTimeOffset.UtcNow;
            return this;
        }

        public string Name { get; }
        public TimeSpan Duration => EndTime - StartTime;
        public DateTimeOffset StartTime { get; private set; }
        public DateTimeOffset EndTime { get; private set; }
        public IReadOnlyCollection<Measurement> SubMeasurements { get => subMeasurements.AsReadOnly(); }

        public Measurement AddSubMeasurement(Measurement measurement) {
            subMeasurements.Add(measurement);
            return this;
        }

        public override string ToString() {
            return $"{Name} - {Duration}";
        }
    }
}
