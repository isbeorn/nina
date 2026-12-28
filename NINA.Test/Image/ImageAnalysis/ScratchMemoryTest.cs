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
using NINA.Image.ImageAnalysis;
using NUnit.Framework;
using System;
using System.Threading;

namespace NINA.Test.Image.ImageAnalysis {

    [TestFixture]
    public class ScratchMemoryTest {
        private const int Megabyte = 1024 * 1024;

        private ScratchMemory sut = null!;

        [SetUp]
        public void SetUp() {
            sut = new ScratchMemory(TimeSpan.FromMinutes(1));
        }

        [Test]
        public void Rent_SameOrSmallerSize_ReusesTheMemory() {
            using (var first = sut.Rent(2 * Megabyte)) {
                first.Span.Fill(1);
            }

            sut.KeptLength.Should().Be(2 * Megabyte);

            using (var second = sut.Rent(Megabyte)) {
                second.Span.Length.Should().Be(Megabyte);
                second.Span.ContainsAnyExcept((byte)1).Should().BeFalse("the same memory still has its content");
                sut.KeptLength.Should().Be(0);
            }

            sut.KeptLength.Should().Be(2 * Megabyte);
        }

        [Test]
        public void Rent_LargerSize_ReplacesTheMemory() {
            sut.Rent(Megabyte).Dispose();

            using (var larger = sut.Rent(3 * Megabyte)) {
                larger.Span.Length.Should().Be(3 * Megabyte);
                larger.Span.Fill(1);
                sut.KeptLength.Should().Be(0);
            }

            sut.KeptLength.Should().Be(3 * Megabyte);
        }

        [Test]
        public void Rent_SeveralAtOnce_AreSeparateAndOnlyTheLargestIsKept() {
            var small = sut.Rent(Megabyte);
            var large = sut.Rent(3 * Megabyte);
            var medium = sut.Rent(2 * Megabyte);

            small.Span.Fill(1);
            large.Span.Fill(2);
            medium.Span.Fill(3);

            small.Span.ContainsAnyExcept((byte)1).Should().BeFalse();
            large.Span.ContainsAnyExcept((byte)2).Should().BeFalse();
            medium.Span.ContainsAnyExcept((byte)3).Should().BeFalse();

            small.Dispose();
            sut.KeptLength.Should().Be(Megabyte);
            large.Dispose();
            sut.KeptLength.Should().Be(3 * Megabyte);
            medium.Dispose();
            sut.KeptLength.Should().Be(3 * Megabyte);
        }

        [Test]
        public void Rent_Nothing_IsEmptyAndKeepsNothing() {
            using (var block = sut.Rent(0)) {
                block.Span.IsEmpty.Should().BeTrue();
            }

            sut.KeptLength.Should().Be(0);
        }

        [Test]
        public void Return_NotUsedForAWhile_ReleasesTheMemory() {
            sut = new ScratchMemory(TimeSpan.FromMilliseconds(50));

            sut.Rent(Megabyte).Dispose();

            SpinWait.SpinUntil(() => sut.KeptLength == 0, TimeSpan.FromSeconds(10)).Should().BeTrue();

            using var block = sut.Rent(Megabyte);
            block.Span.Fill(1);
        }
    }
}
