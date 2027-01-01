#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using ASCOM.Common.Interfaces;
using NINA.Core.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NINA.Equipment.Equipment {
    public class AscomLogger : ILogger {
        public LogLevel LoggingLevel { get; set; }

        public void Log(LogLevel level, string message) {
            switch (level) {
                case LogLevel.Fatal:
                    Logger.Error(message);
                    break;
                case LogLevel.Error:
                    Logger.Error(message);
                    break;
                case LogLevel.Debug:
                    Logger.Debug(message);
                    break;
                case LogLevel.Verbose:
                    Logger.Trace(message);
                    break;
                case LogLevel.Warning:
                    Logger.Warning(message);
                    break;
                case LogLevel.Information:
                    // Info logs of ASCOM calls are for debugging purposes only
                    Logger.Debug(message);
                    break;
                default:
                    Logger.Trace(message);
                    break;
            }
        }

        public void SetMinimumLoggingLevel(LogLevel level) {
            LoggingLevel = level;
        }
    }
}
