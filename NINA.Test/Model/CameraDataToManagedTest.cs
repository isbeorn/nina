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
using NINA.Core.Model;
using System.Runtime.InteropServices;

namespace NINA.Test.Model {

    [TestFixture]
    public class CameraDataToManagedTest {

        [TestCase(1, 1, 16, false)]
        [TestCase(17, 3, 16, false)]
        [TestCase(1, 1031, 14, false)]
        [TestCase(1031, 1, 12, true)]
        [TestCase(33, 65, 16, true)]
        public void GetData_SixteenBitSource_MatchesShiftedCopy(int width, int height, int bitDepth, bool bitScaling) {
            var random = new Random(width);
            var source = Enumerable.Range(0, width * height).Select(_ => (ushort)random.Next(ushort.MaxValue + 1)).ToArray();
            source[0] = ushort.MaxValue;
            int shift = bitScaling ? 16 - bitDepth : 0;

            var result = Copy(source, width, height, bitDepth, bitScaling);

            result.Should().Equal(source.Select(value => (ushort)(value << shift)));
        }

        [TestCase(1, 1)]
        [TestCase(33, 7)]
        public void GetData_EightBitSource_WidensWithoutScaling(int width, int height) {
            var source = Enumerable.Range(0, width * height).Select(value => (byte)(255 - value)).ToArray();

            var result = Copy(source, width, height, 8, true);

            result.Should().Equal(source.Select(value => (ushort)value));
        }

        private static ushort[] Copy(Array source, int width, int height, int bitDepth, bool bitScaling) {
            var handle = GCHandle.Alloc(source, GCHandleType.Pinned);

            try {
                return new CameraDataToManaged(handle.AddrOfPinnedObject(), width, height, bitDepth, bitScaling).GetData();
            } finally {
                handle.Free();
            }
        }
    }
}
