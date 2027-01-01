#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FLI;
using FluentAssertions;
using NUnit.Framework;
using System.Runtime.InteropServices;

namespace NINA.Test.Equipment.SDK.CameraSDKs.FLISDK {

    [TestFixture]
    public class FLICameraSDKTest {

        [Test]
        public void ReadNameList_NoList_ReturnsEmptyList() {
            LibFLI.ReadNameList(IntPtr.Zero).Should().BeEmpty();
        }

        [TestCase()]
        [TestCase("flipro0;MicroLine ML1001")]
        [TestCase("flipro0;MicroLine ML1001", "flipro1;ProLine PL16803", "flipro2;CenterLine CL1-5")]
        public void ReadNameList_ReturnsEntriesUpToTerminator(params string[] entries) {
            IntPtr[] strings = entries.Select(Marshal.StringToHGlobalAnsi).ToArray();
            IntPtr list = Marshal.AllocHGlobal((strings.Length + 1) * IntPtr.Size);

            try {
                Marshal.Copy(strings, 0, list, strings.Length);
                Marshal.WriteIntPtr(list, strings.Length * IntPtr.Size, IntPtr.Zero);

                LibFLI.ReadNameList(list).Should().Equal(entries);
            } finally {
                Marshal.FreeHGlobal(list);
                Array.ForEach(strings, Marshal.FreeHGlobal);
            }
        }
    }
}
