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
using NINA.Image.RawConverter;
using NUnit.Framework;
using System;
using System.Runtime.InteropServices;

namespace NINA.Test.Image.RawConverter {

    /// <summary>
    /// The temperature is read from fixed offsets of the LibRaw structure. These tests fail when they do not fit to the DLL anymore.
    /// </summary>
    [TestFixture]
    public class LibRawCameraTemperatureTest {

        [TestCase(23)]
        [TestCase(127)]
        [TestCase(0)]
        [TestCase(-3)]
        [TestCase(-127)]
        public void Canon_IsReadFromTheShotInfo(int temperature) {
            LibRawConverter.ReadCameraTemperature(TestDng.CreateCanon(temperature)).Should().Be(temperature);
        }

        [Test]
        public void MissingTemperature_IsNotANumber() {
            LibRawConverter.ReadCameraTemperature(TestDng.CreateCanon()).Should().Be(float.NaN);
        }

        /// <summary>
        /// Verifies temperatures below zero, which LibRaw reads as unsigned bytes for these cameras.
        /// </summary>
        [TestCase(23)]
        [TestCase(0)]
        [TestCase(-3)]
        public void PentaxAndSony_AreSignedBytes(sbyte temperature) {
            LibRawConverter.ReadCameraTemperature(TestDng.CreatePentax(temperature)).Should().Be(temperature);
            LibRawConverter.ReadCameraTemperature(TestDng.CreateSony(temperature)).Should().Be(temperature);
        }

        /// <summary>
        /// Fails with every update of LibRaw as a reminder to compare the offsets in LibRawConverter with the new libraw_types.h.
        /// </summary>
        [Test]
        public void Offsets_WereComparedWithThisVersionOfLibRaw() {
            LibRawConverter.ReadCameraTemperature(TestDng.CreateCanon(1));

            Marshal.PtrToStringAnsi(GetLibRawVersion()).Should().Be("0.22.1-Release");
        }

        [DllImport("libraw_0_22_1.dll", EntryPoint = "libraw_version", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr GetLibRawVersion();
    }
}
