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

namespace NINA.Profile.Interfaces {
    public interface IAlpacaSettings : ISettings {
        int NumberOfPolls { get; set; }
        int PollInterval { get; set; }
        int DiscoveryPort { get; set; }
        double DiscoveryDuration { get; set; }
        bool ResolveDnsName{ get; set; }
        bool UseIPv4 { get; set; }
        bool UseIPv6 { get; set; }
        bool UseHttps { get; set; }
    }
}
