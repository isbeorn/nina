#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using NINA.Image.ImageData;
using NUnit.Framework;
using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace NINA.Test.Image.RawConverter {

    [TestFixture]
    public class LibRawConverterCopyTest {
        private static readonly Type converterType = typeof(ImageDataFactory).Assembly.GetType("NINA.Image.RawConverter.LibRawConverter", throwOnError: true)!;

        [Test]
        public void CopyUshortFrame_MatchesThePixelByPixelCopy(
                [Values(1, 7, 8, 9, 40, 67)] int width,
                [Values(1, 2, 13)] int height,
                [Values(0, 8, 12, 14, 16)] int bitDepth,
                [Values(false, true)] bool bitScaling) {
            var random = new Random(width * 1000 + height * 100 + bitDepth);
            const int left = 3;
            const int top = 2;
            var stride = width + left + 5;
            var source = new ushort[stride * (height + top + 1)];

            // Values that stay below the bit depth, with a few single outliers that raise it in the middle of a row
            for (var i = 0; i < source.Length; i++) {
                source[i] = random.Next(20) == 0 ? (ushort)random.Next(1 << random.Next(8, 17)) : (ushort)random.Next(256);
            }

            var frame = Activator.CreateInstance(converterType.GetNestedType("ActiveFrame", BindingFlags.NonPublic)!, left, top, width, height, stride)!;
            var handle = GCHandle.Alloc(source, GCHandleType.Pinned);
            try {
                var method = converterType.GetMethod("CopyUshortFrame", BindingFlags.Static | BindingFlags.NonPublic)!;
                var result = method.Invoke(null, new object[] { handle.AddrOfPinnedObject(), frame, bitDepth, bitScaling })!;
                T Get<T>(string name) => (T)result.GetType().GetProperty(name)!.GetValue(result)!;

                var expected = CopyPixelByPixel(source, left, top, width, height, stride, bitDepth, bitScaling);

                Get<ushort[]>("Pixels").Should().Equal(expected.Pixels);
                Get<ushort>("MaxPixelValue").Should().Be(expected.Max);
                Get<int>("EffectiveBitDepth").Should().Be(expected.BitDepth);
                Get<int>("OutputBitDepth").Should().Be(bitScaling ? 16 : expected.BitDepth);
            } finally {
                handle.Free();
            }
        }

        // The algorithm before rows were copied as a whole
        private static (ushort[] Pixels, ushort Max, int BitDepth) CopyPixelByPixel(ushort[] source, int left, int top, int width, int height, int stride, int bitDepth, bool bitScaling) {
            var pixels = new ushort[width * height];
            var effective = bitDepth is >= 1 and <= 16 ? bitDepth : 16;
            var shift = bitScaling ? 16 - effective : 0;
            var written = 0;
            ushort max = 0;

            for (var y = 0; y < height; y++) {
                for (var x = 0; x < width; x++) {
                    var value = source[(top + y) * stride + left + x];
                    max = Math.Max(max, value);
                    if (value > (1 << effective) - 1) {
                        var previous = shift;
                        effective = 0;
                        for (var rest = (int)value; rest > 0; rest >>= 1) {
                            effective++;
                        }
                        shift = bitScaling ? 16 - effective : 0;
                        if (bitScaling && previous > shift) {
                            for (var i = 0; i < written; i++) {
                                pixels[i] = (ushort)(pixels[i] >> (previous - shift));
                            }
                        }
                    }
                    pixels[written++] = (ushort)(value << shift);
                }
            }

            return (pixels, max, effective);
        }
    }
}
