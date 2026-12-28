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
using NINA.Image.Interfaces;
using NINA.Image.RawConverter;
using NUnit.Framework;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NINA.Test.Image.RawConverter {

    [TestFixture]
    public class LibRawConverterDamagedFileTest {
        private const int Width = 64;
        private const int Height = 48;
        private const ushort IntactValue = 1 << 13;

        // Each sample that equals its prediction takes one bit
        private const int ScanLength = Width * Height / 8;

        [Test]
        public async Task Convert_IntactFile_ReturnsTheSamples() {
            var image = await Convert(CreateCompressedDng(new byte[ScanLength]));

            image.Properties.BitDepth.Should().Be(14);
            image.Data.FlatArray.Should().HaveCount(Width * Height);
            image.Data.FlatArray.Should().OnlyContain(x => x == IntactValue);
        }

        [Test]
        public async Task Convert_FileThatEndsEarly_Throws() {
            var file = CreateCompressedDng(new byte[ScanLength]);

            var convert = () => Convert(file[..^(ScanLength / 2)]);

            await convert.Should().ThrowAsync<InvalidOperationException>().WithMessage("LibRaw unpack failed*");
        }

        // LibRaw only counts samples that cannot be right and calls its data error handler, the result of unpack stays 0.
        // This shows what happens today. It has to change when the converter starts to report such a file.
        [Test]
        public async Task Convert_FileWithADamagedSample_IsAcceptedWithoutAnError() {
            var scan = new byte[ScanLength];
            // One byte in the middle of row 12 now holds a sample that is larger than 14 bit
            scan[100] = 0xA0;

            var image = await Convert(CreateCompressedDng(scan));

            var damaged = Enumerable.Range(0, Width * Height).Where(i => image.Data.FlatArray[i] != IntactValue).ToArray();
            damaged.Should().Equal(Enumerable.Range(0, 16).Select(i => (12 * Width) + 32 + (2 * i)));
            damaged.Should().OnlyContain(i => image.Data.FlatArray[i] == 3 * IntactValue);
            image.Properties.BitDepth.Should().Be(15);
        }

        private static Task<IImageData> Convert(byte[] file) {
            var converter = RawConverterFactory.CreateInstance(new ImageDataFactoryTestUtility().ImageDataFactory);
            return converter.Convert(new MemoryStream(file), 14, false, "dng", new ImageMetaData());
        }

        /// <summary>
        /// The smallest Bayer DNG with lossless JPEG compression that LibRaw opens
        /// </summary>
        private static byte[] CreateCompressedDng(byte[] scan) {
            const ushort bytes = 1, ascii = 2, shorts = 3, longs = 4;
            const int entries = 14;
            const int makeOffset = 8 + 2 + entries * 12 + 4;
            const int dataOffset = makeOffset + 8;

            byte[] jpeg = [
                0xFF, 0xD8,
                // Huffman table: the code 0 stands for a difference of 0, the code 10 for a difference of 15 bits
                0xFF, 0xC4, 0, 21, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 15,
                // Lossless frame: 14 bit, two components with half of the width each
                0xFF, 0xC3, 0, 14, 14, 0, Height, 0, Width / 2, 2, 1, 0x11, 0, 2, 0x11, 0,
                // Scan: both components use the table above and predict from the left neighbor
                0xFF, 0xDA, 0, 10, 2, 1, 0, 2, 0, 1, 0, 0,
                .. scan,
                0xFF, 0xD9];

            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write("II"u8);
            writer.Write((ushort)42);
            writer.Write(8);
            writer.Write((ushort)entries);

            void Entry(ushort tag, ushort type, int count, int value) {
                writer.Write(tag);
                writer.Write(type);
                writer.Write(count);
                writer.Write(value);
            }

            Entry(254, longs, 1, 0);
            Entry(256, longs, 1, Width);
            Entry(257, longs, 1, Height);
            Entry(258, shorts, 1, 14);
            Entry(259, shorts, 1, 7);
            Entry(262, shorts, 1, 32803);
            Entry(271, ascii, 5, makeOffset);
            Entry(273, longs, 1, dataOffset);
            Entry(277, shorts, 1, 1);
            Entry(278, longs, 1, Height);
            Entry(279, longs, 1, jpeg.Length);
            Entry(33421, shorts, 2, 2 | (2 << 16));
            Entry(33422, bytes, 4, BitConverter.ToInt32([0, 1, 1, 2]));
            Entry(50706, bytes, 4, BitConverter.ToInt32([1, 4, 0, 0]));
            writer.Write(0);
            writer.Write(Encoding.ASCII.GetBytes("NINA\0\0\0\0"));
            writer.Write(jpeg);

            writer.Flush();
            return stream.ToArray();
        }
    }
}
