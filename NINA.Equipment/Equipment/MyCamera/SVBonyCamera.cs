#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Equipment.Interfaces;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NINA.Equipment.Equipment.MyCamera {
    public class SVBonyCamera : GenericCamera {
        private ISVBonySDK svBonySdk;

        public SVBonyCamera(string id, string name, string driverVersion, ISVBonySDK sdk, IProfileService profileService, IExposureDataFactory exposureDataFactory) : base(id,name,category: "SVBony", driverVersion,supportBitScaling: true, sdk, profileService, exposureDataFactory) {
            this.svBonySdk = sdk;
        }

        protected override void Initialize() {
            base.Initialize();
            this.BadPixelCorrection = profileService.ActiveProfile.CameraSettings.BadPixelCorrection;
            this.BadPixelCorrectionThreshold = profileService.ActiveProfile.CameraSettings.BadPixelCorrectionThreshold;
        }

        public bool BadPixelCorrection {
            get => svBonySdk.GetBadPixelCorrection();
            set {
                if (svBonySdk.SetBadPixelCorrection(value)) {
                    profileService.ActiveProfile.CameraSettings.BadPixelCorrection = value;
                    RaisePropertyChanged();
                }
            }
        }

        public int MinBadPixelCorrectionThreshold => svBonySdk.GetMinBadPixelCorrectionThreshold();

        public int MaxBadPixelCorrectionThreshold => svBonySdk.GetMaxBadPixelCorrectionThreshold();

        public int BadPixelCorrectionThreshold {
            get => svBonySdk.GetBadPixelCorrectionThreshold();
            set {
                if (svBonySdk.SetBadPixelCorrectionThreshold(value)) {
                    profileService.ActiveProfile.CameraSettings.BadPixelCorrectionThreshold = value;
                    RaisePropertyChanged();
                }
            }
        }
    }
}
