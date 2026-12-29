#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using NINA.Equipment.SDK.CameraSDKs.SBIGSDK.SbigSharp;
using System.Runtime.CompilerServices;

namespace NINA.Test.Equipment.SDK.CameraSDKs.SBIGSDK {

    [TestFixture]
    public class SbigSharpTest {
        private const SBIG.Cmd Command = SBIG.Cmd.CC_QUERY_TEMPERATURE_STATUS;

        private static readonly TestCaseData[] Commands = [
            CreateCase("Parameters", x => SBIG.UnivDrvCommand(Command, x)),
            CreateCase("ParametersAndResults", x => SBIG.UnivDrvCommand(Command, x, new SBIG.QueryTemperatureStatusResults2())),
            CreateCase("ReturnedResults", x => SBIG.UnivDrvCommand<SBIG.QueryTemperatureStatusResults2>(Command, x)),
            CreateCase("OutComplex", x => SBIG.UnivDrvCommand_OutComplex(Command, x, new SBIG.QueryTemperatureStatusResults2()))
        ];

        [TestCaseSource(nameof(Commands))]
        public void FailedCommand_ReleasesTheParameters(Action<object> command) {
            WeakReference parameters = RunWithoutDevice(command);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            parameters.IsAlive.Should().BeFalse("a pinned object is never collected");
        }

        private static TestCaseData CreateCase(string name, Action<object> command) {
            return new TestCaseData(command).SetArgDisplayNames(name);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference RunWithoutDevice(Action<object> command) {
            var parameters = new SBIG.QueryTemperatureStatusParams();
            command.Invoking(x => x(parameters)).Should().Throw<SBIG.FailedOperation>();
            return new WeakReference(parameters);
        }
    }
}
