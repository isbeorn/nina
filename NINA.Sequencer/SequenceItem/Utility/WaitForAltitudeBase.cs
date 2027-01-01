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
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NINA.Sequencer.SequenceItem.Utility {
    using Newtonsoft.Json;
    using NINA.Astrometry;
    using NINA.Core.Enum;
    using NINA.Profile.Interfaces;
    using System.Collections.Generic;

    public abstract class WaitForAltitudeBase : SequenceItem {

        public WaitForAltitudeBase(IProfileService profileService, bool useCustomHorizon) {
            ProfileService = profileService;
            Data = new WaitLoopData(profileService, useCustomHorizon, GetType().Name);
        }

        public IProfileService ProfileService { get; set; }

        [JsonProperty]
        public WaitLoopData Data { get; set; }

        private IList<string> issues = new List<string>();

        public IList<string> Issues {
            get => issues;
            set {
                issues = value;
                RaisePropertyChanged();
            }
        }

        public abstract void CalculateExpectedTime();

        #region Obsolete Migration Properties

        [JsonProperty(propertyName: "Comparator")]
        private ComparisonOperatorEnum DeprecatedComparator {
            set {
                switch (value) {
                    case ComparisonOperatorEnum.GREATER_THAN_OR_EQUAL:
                        value = ComparisonOperatorEnum.GREATER_THAN;
                        break;
                    case ComparisonOperatorEnum.LESS_THAN_OR_EQUAL:
                        value = ComparisonOperatorEnum.LESS_THAN;
                        break;
                }
                Data.Comparator = value;
            }
        }
        [Obsolete]
        [JsonIgnore]
        public ComparisonOperatorEnum Comparator { get; set; }

        [JsonProperty(propertyName: "UserMoonAltitude")]
        private double DeprecatedUserMoonAltitude { set => Data.Offset = value; }
        [Obsolete]
        [JsonIgnore]
        public double UserMoonAltitude { get; set; }

        [JsonProperty(propertyName: "UserSunAltitude")]
        private double DeprecatedUserSunAltitude { set => Data.Offset = value; }
        [Obsolete]
        [JsonIgnore]
        public double UserSunAltitude { get; set; }

        [JsonProperty(propertyName: "AltitudeOffset")]
        private double DeprecatedAltitudeOffset { set => Data.Offset = value; }

        [Obsolete]
        [JsonIgnore]
        public double AltitudeOffset { get; set; }

        [JsonProperty(propertyName: "Altitude")]
        private double DeprecatedAltitude { set => Data.Offset = value; }

        [Obsolete]
        [JsonIgnore]
        public double Altitude { get; set; }

        [JsonProperty(propertyName: "Coordinates")]
        private InputCoordinates DeprecatedCoordinates { set => Data.Coordinates = value; }

        [Obsolete]
        [JsonIgnore]
        public InputCoordinates Coordinates { get; set; }
        #endregion
    }
}


