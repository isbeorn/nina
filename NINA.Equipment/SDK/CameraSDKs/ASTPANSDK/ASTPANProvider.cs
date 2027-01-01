#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Interfaces;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NINA.Equipment.SDK.CameraSDKs.ASTPANSDK {
    [Export(typeof(IEquipmentProvider))]
    public class ASTPANProvider : IEquipmentProvider<ICamera> {
        public string Name => "ASTPAN";
        public string ContentId => this.GetType().FullName;
        private IProfileService profileService;
        private IASTPANPInvokeProxy astpanPInvoke;
        private IExposureDataFactory exposureDataFactory;

        [ExcludeFromCodeCoverage]
        [ImportingConstructor]
        public ASTPANProvider(IProfileService profileService, IExposureDataFactory exposureDataFactory) : this(profileService, exposureDataFactory, new ASTPANPInvokeProxy()) {
        }

        public ASTPANProvider(IProfileService profileService, IExposureDataFactory exposureDataFactory, IASTPANPInvokeProxy sVBonyPInvoke) {
            this.profileService = profileService;
            this.exposureDataFactory = exposureDataFactory;
            this.astpanPInvoke = sVBonyPInvoke;
        }

        public IList<ICamera> GetEquipment() {
            Logger.Debug("Getting ASTPAN Cameras");
            var devices = new List<ICamera>();
            astpanPInvoke.ASTPANGetNumOfCameras(out var cameras);
            if (cameras > 0) {
                for (var i = 0; i < cameras; i++) {
                    astpanPInvoke.ASTPANGetCameraInfo(out var info, i);


                    devices.Add(new GenericCamera(info.CameraID.ToString(), info.Name, "AstpanCam", "1.0", false, new ASTPANSDK((int)info.CameraID), profileService, exposureDataFactory));
                }
            }
            return devices;
        }
    }
}
