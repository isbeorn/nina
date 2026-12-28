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
using System.Linq;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.Test.Image.ImageAnalysis {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class FrameReductionTest {

        /// <summary>
        /// The widths cover every remainder of a vector with 32 samples
        /// </summary>
        [Test]
        public void Create_EveryPixel_IsTheMeanOfItsBlock([Values(false, true)] bool color) {
            for (int width = 800; width < 832; width++) {
                int height = width - 240;
                ushort[] samples = CreateSamples(width, height, color, width);

                BitmapSource reduced = FrameReduction.Create(CreateFrame(samples, width, height, color), 100, 66);

                reduced.IsFrozen.Should().BeTrue();
                reduced.Format.Should().Be(PixelFormats.Pbgra32);
                reduced.DpiX.Should().Be(96);
                Pixels(reduced).Should().Equal(ReduceSimple(samples, width, height, color, 100, 66), "width {0}", width);
            }
        }

        [Test]
        public void Create_ConstantFrame_KeepsTheLevel([Values(false, true)] bool color, [Values(0, 255, 256, 32768, 65535)] int level) {
            var samples = new ushort[900 * 700 * (color ? 3 : 1)];
            Array.Fill(samples, (ushort)level);
            byte expected = color ? (byte)(level >> 8) : (byte)Math.Round(level / 257d);

            byte[] pixels = Pixels(FrameReduction.Create(CreateFrame(samples, 900, 700, color), 100, 77));

            pixels.Where((_, i) => i % 4 == 3).Should().OnlyContain(alpha => alpha == byte.MaxValue);
            pixels.Where((_, i) => i % 4 != 3).Should().OnlyContain(value => value == expected);
        }

        [Test]
        public void CanReduce_OnlyLargeFrozenFramesWith16Bits() {
            FrameReduction.CanReduce(CreateFrame(new ushort[800 * 640], 800, 640, false), 100, 80).Should().BeTrue();
            FrameReduction.CanReduce(CreateFrame(new ushort[800 * 640 * 3], 800, 640, true), 100, 80).Should().BeTrue();

            FrameReduction.CanReduce(CreateFrame(new ushort[799 * 640], 799, 640, false), 100, 80).Should().BeFalse("the blocks are too narrow");
            FrameReduction.CanReduce(CreateFrame(new ushort[800 * 639], 800, 639, false), 100, 80).Should().BeFalse("the blocks are too low");
            FrameReduction.CanReduce(CreateFrame(new ushort[800 * 4], 800, 4, false), 100, 0).Should().BeFalse("nothing would be left");
            FrameReduction.CanReduce(CreateFrame(new ushort[800 * 640], 800, 640, false).Clone(), 100, 80).Should().BeFalse("the image can still change");
            FrameReduction.CanReduce(null, 100, 80).Should().BeFalse();

            BitmapSource annotated = BitmapSource.Create(800, 640, 96, 96, PixelFormats.Bgr24, null, new byte[2400 * 640], 2400);
            annotated.Freeze();
            FrameReduction.CanReduce(annotated, 100, 80).Should().BeFalse();
        }

        private static byte[] ReduceSimple(ushort[] samples, int sourceWidth, int sourceHeight, bool color, int width, int height) {
            int channels = color ? 3 : 1;
            var pixels = new byte[width * height * 4];

            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    for (int channel = 0; channel < 3; channel++) {
                        long sum = 0;
                        int count = 0;
                        for (int row = y * sourceHeight / height; row < (y + 1) * sourceHeight / height; row++) {
                            for (int column = x * sourceWidth / width; column < (x + 1) * sourceWidth / width; column++) {
                                sum += samples[(row * sourceWidth + column) * channels + (color ? channel : 0)];
                                count++;
                            }
                        }

                        long level = color ? sum / (256 * count) : (sum + 128 * count) / (257 * count);
                        pixels[(y * width + x) * 4 + 2 - channel] = (byte)level;
                    }

                    pixels[(y * width + x) * 4 + 3] = byte.MaxValue;
                }
            }

            return pixels;
        }

        private static ushort[] CreateSamples(int width, int height, bool color, int seed) {
            var random = new Random(seed);
            var samples = new ushort[width * height * (color ? 3 : 1)];
            for (int i = 0; i < samples.Length; i++) {
                samples[i] = random.Next(20) == 0 ? ushort.MaxValue : (ushort)random.Next(65536);
            }

            return samples;
        }

        private static BitmapSource CreateFrame(ushort[] samples, int width, int height, bool color) {
            BitmapSource frame = BitmapSource.Create(
                width, height, 72, 72, color ? PixelFormats.Rgb48 : PixelFormats.Gray16, null, samples, width * (color ? 6 : 2));
            frame.Freeze();
            return frame;
        }

        private static byte[] Pixels(BitmapSource image) {
            var pixels = new byte[image.PixelWidth * 4 * image.PixelHeight];
            image.CopyPixels(pixels, image.PixelWidth * 4, 0);
            return pixels;
        }
    }
}
