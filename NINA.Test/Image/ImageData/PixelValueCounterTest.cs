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
using NINA.Image.ImageData;
using NUnit.Framework;
using System;
using System.Linq;

namespace NINA.Test.Image.ImageData {

    [TestFixture]
    public class PixelValueCounterTest {

        [Test]
        public void Count_EveryLength_CountsEachPixelOnce([Values(1, 3, ushort.MaxValue + 1)] int range) {
            for (var length = 0; length < 20; length++) {
                var pixels = CreatePixels(length, range);

                PixelValueCounter.Count(pixels).ToArray().Should().Equal(CountDirectly(pixels), "there are {0} pixels", length);
            }
        }

        [Test]
        public void Count_LargeFrame_CountsEachPixelOnce([Values(1, 40, ushort.MaxValue + 1)] int range) {
            var pixels = CreatePixels(1_000_003, range);

            PixelValueCounter.Count(pixels).SequenceEqual(CountDirectly(pixels)).Should().BeTrue();
        }

        [Test]
        public void AddInterleaved_EveryWidth_AddsEachChannelToItsCounts([Values(1, 3, ushort.MaxValue + 1)] int range) {
            for (var width = 1; width < 14; width++) {
                var rows = new[] { CreatePixels(width * 3, range), CreatePixels((width * 3) + 1, range)[1..] };
                var counts = new int[3 * PixelValueCounter.ValueCount];

                foreach (var row in rows) {
                    PixelValueCounter.AddInterleaved(row, counts);
                }

                for (var channel = 0; channel < 3; channel++) {
                    var expected = rows.SelectMany(row => row.Where((_, index) => index % 3 == channel)).ToArray();
                    counts.Skip(channel * PixelValueCounter.ValueCount).Take(PixelValueCounter.ValueCount)
                        .Should().Equal(CountDirectly(expected), "the width is {0} and the channel is {1}", width, channel);
                }
            }
        }

        private static ushort[] CreatePixels(int length, int range) {
            var random = new Random(length);
            return Enumerable.Range(0, length).Select(_ => (ushort)(ushort.MaxValue - random.Next(range))).ToArray();
        }

        private static int[] CountDirectly(ushort[] pixels) {
            var counts = new int[ushort.MaxValue + 1];
            foreach (var pixel in pixels) {
                counts[pixel]++;
            }

            return counts;
        }
    }
}
