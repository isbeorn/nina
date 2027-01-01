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

namespace NINA.Equipment.SDK.CameraSDKs.ASTPANSDK {
    class AstpanControl {
        private ASTPAN_MUL_CONFIG capabilities;

        public AstpanControl(ASTPAN_AUTO_TYPE index, ASTPAN_MUL_CONFIG capabilities) {
            this.Index = index;
            this.capabilities = capabilities;
        }

        public ASTPAN_AUTO_TYPE Index { get; }
        public int Min { get => capabilities.r_MinValue; }
        public int Max { get => capabilities.r_MaxValue; }
        public bool Supported { get => capabilities.r_IsSupported > 0; }
    }
}
