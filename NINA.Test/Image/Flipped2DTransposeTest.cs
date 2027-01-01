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
using Moq;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;

namespace NINA.Test.Image {

    [TestFixture]
    public class Flipped2DTransposeTest {

        private static readonly object[] Sizes = {
            new object[] { 0, 5 },
            new object[] { 5, 0 },
            new object[] { 1, 1 },
            new object[] { 1, 97 },
            new object[] { 97, 1 },
            new object[] { 2, 3 },
            new object[] { 31, 33 },
            new object[] { 32, 32 },
            new object[] { 65, 129 },
            new object[] { 211, 67 }
        };

        [TestCaseSource(nameof(Sizes))]
        public async Task Flipped2D_AllElementTypes_MatchesNaiveTransposeWithWrappingCast(int width, int height) {
            var random = new Random(width * 1000 + height);

            await Verify(width, height, () => (byte)random.Next(), value => value);
            await Verify(width, height, () => Pick(random, short.MinValue, (short)-1, (short)random.Next()), value => unchecked((ushort)value));
            await Verify(width, height, () => Pick(random, ushort.MaxValue, (ushort)0, (ushort)random.Next()), value => value);
            await Verify(width, height, () => Pick(random, uint.MaxValue, 65536u, (uint)random.Next()), value => unchecked((ushort)value));
            await Verify(width, height, () => Pick(random, int.MinValue, -1, random.Next(-200000, 200000)), value => unchecked((ushort)value));
        }

        private static T Pick<T>(Random random, T first, T second, T other) {
            return random.Next(8) switch {
                0 => first,
                1 => second,
                _ => other
            };
        }

        private static async Task Verify<T>(int width, int height, Func<T> next, Func<T, ushort> cast) {
            var input = new T[width, height];
            var expected = new ushort[width * height];

            for (int x = 0; x < width; x++) {
                for (int y = 0; y < height; y++) {
                    input[x, y] = next();
                    expected[y * width + x] = cast(input[x, y]);
                }
            }

            ushort[]? actual = null;
            var imageDataFactory = new Mock<IImageDataFactory>();
            imageDataFactory
                .Setup(x => x.CreateBaseImageData(It.IsAny<IImageArray>(), width, height, 16, false, It.IsAny<ImageMetaData>()))
                .Callback((IImageArray array, int w, int h, int bitDepth, bool isBayered, ImageMetaData metaData) => actual = array.FlatArray);

            await new Flipped2DExposureData(input, 16, false, new ImageMetaData(), imageDataFactory.Object).ToImageData();

            actual.Should().Equal(expected, because: $"{typeof(T).Name} {width}x{height}");
        }

        [Test]
        public void Flipped2D_UnsupportedElementType_Throws() {
            Action act = () => new Flipped2DExposureData(new sbyte[2, 2], 16, false, new ImageMetaData(), Mock.Of<IImageDataFactory>());

            act.Should().Throw<NotSupportedException>();
        }
    }
}
