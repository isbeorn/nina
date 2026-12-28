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
using K4os.Compression.LZ4;
using NINA.Core.Enum;
using NINA.Image.FileFormat;
using NINA.Image.FileFormat.XISF;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace NINA.Test.Image.FileFormat {

    [TestFixture]
    public class XISFDataTest {

        // Around the 16 pixels of one vector step and a size that takes many steps
        private static readonly int[] pixelCounts = { 0, 1, 15, 16, 17, 33, 5003 };

        /// <summary>
        /// Verifies pixels are encoded exactly like the straightforward copy, shuffle and compress sequence, both by the public constructors and in saved files.
        /// </summary>
        [Test]
        public async Task DataBlock_MatchesReferenceEncoding([Values] XISFCompressionTypeEnum compression, [Values] bool shuffle, [Values] bool is32Bit, [Values] bool isNoise) {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, nameof(XISFDataTest), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                foreach (int count in pixelCounts) {
                    ushort[] pixels = CreatePixels(count, isNoise);
                    int[] pixels32 = Array.ConvertAll(pixels, x => isNoise ? x * -40503 : x * 3);
                    byte[] bytes = is32Bit ? MemoryMarshal.AsBytes<int>(pixels32).ToArray() : MemoryMarshal.AsBytes<ushort>(pixels).ToArray();
                    byte[] expected = EncodeReference(bytes, is32Bit ? sizeof(int) : sizeof(ushort), compression, shuffle);
                    bool isCompressed = compression != XISFCompressionTypeEnum.NONE && expected.Length <= bytes.Length;
                    if (!isCompressed) {
                        expected = bytes;
                    }

                    FileSaveInfo CreateSaveInfo() => new() {
                        FilePath = directory,
                        FilePattern = "frame" + count,
                        FileType = FileTypeEnum.XISF,
                        XISFCompressionType = compression,
                        XISFByteShuffling = shuffle,
                        XISFChecksumType = XISFChecksumTypeEnum.SHA256
                    };

                    XISFData data = is32Bit ? new XISFData(pixels32, CreateSaveInfo()) : new XISFData(pixels, CreateSaveInfo());
                    IImageArray imageArray = is32Bit ? new ImageArrayInt(pixels32) : new ImageArray(pixels);
                    string file = await new ImageDataFactoryTestUtility().ImageDataFactory
                        .CreateBaseImageData(imageArray, count, 1, 16, false, new ImageMetaData())
                        .SaveToDisk(CreateSaveInfo(), CancellationToken.None);

                    data.Data.Should().HaveCount(expected.Length);
                    data.Data.AsSpan().SequenceEqual(expected).Should().BeTrue();
                    data.CompressionType.Should().Be(isCompressed ? compression : XISFCompressionTypeEnum.NONE);
                    data.Size.Should().Be((uint)bytes.Length);
                    data.CompressedSize.Should().Be(isCompressed ? (uint)expected.Length : 0);
                    data.Checksum.Should().Be(Convert.ToHexStringLower(SHA256.HashData(expected)));

                    byte[] saved = ReadDataBlock(file, out string checksum);
                    saved.AsSpan().SequenceEqual(expected).Should().BeTrue();
                    checksum.Should().Be("sha-256:" + data.Checksum);
                }
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies a data block that is written in several parts is complete.
        /// </summary>
        [Test]
        public void Save_WritesBlocksOfSeveralMegabytes() {
            ushort[] pixels = CreatePixels(1_300_000, isNoise: true);
            var header = new XISFHeader();
            header.AddImageMetaData(new ImageProperties(1300, 1000, 16, false, 0, 0), "LIGHT", XISFSampleFormat.UInt16);
            var image = new XISF(header);
            image.AddAttachedImage(pixels, new FileSaveInfo());

            using var stream = new MemoryStream();
            image.Save(stream);

            stream.ToArray().AsSpan()[^(pixels.Length * sizeof(ushort))..].SequenceEqual(MemoryMarshal.AsBytes<ushort>(pixels)).Should().BeTrue();
        }

        /// <summary>
        /// Verifies the public constructor takes a snapshot, because callers may reuse their array before they save.
        /// </summary>
        [Test]
        public void Constructor_IsIndependentOfLaterPixelChanges() {
            ushort[] pixels = { 1, 2, 3 };
            var data = new XISFData(pixels, new FileSaveInfo());

            pixels[1] = 99;

            data.Data.Should().Equal(1, 0, 2, 0, 3, 0);
        }

        /// <summary>
        /// Verifies shuffling and its inverse for the item sizes of all XISF sample formats, including blocks that end with an incomplete item.
        /// </summary>
        [Test]
        public void Shuffle_MatchesReferenceForAllItemSizes([Values(1, 2, 4, 8)] int itemSize) {
            var random = new Random(itemSize);

            foreach (int length in new[] { 0, 1, 7, 31, 32, 33, 63, 64, 65, 127, 128, 129, 4099 }) {
                byte[] bytes = new byte[length];
                random.NextBytes(bytes);

                XISFData.Shuffle(bytes, itemSize).Should().Equal(ShuffleReference(bytes, itemSize));
                XISFData.Unshuffle(bytes, itemSize).Should().Equal(UnshuffleReference(bytes, itemSize));
            }
        }

        private static ushort[] CreatePixels(int count, bool isNoise) {
            var random = new Random(count);
            var pixels = new ushort[count];
            for (int i = 0; i < count; i++) {
                pixels[i] = (ushort)(isNoise ? random.Next(ushort.MaxValue + 1) : (i % 97 == 0 ? 60000 : 1000 + random.Next(40)));
            }

            return pixels;
        }

        private static byte[] ReadDataBlock(string file, out string checksum) {
            byte[] bytes = File.ReadAllBytes(file);
            string header = Encoding.UTF8.GetString(bytes, 16, BitConverter.ToInt32(bytes, 8));
            XElement image = XElement.Parse(header).Elements().Single(x => x.Name.LocalName == "Image");
            int[] location = image.Attribute("location")!.Value.Split(':').Skip(1).Select(int.Parse).ToArray();
            checksum = image.Attribute("checksum")!.Value;

            bytes.Should().HaveCount(location[0] + location[1]);
            return bytes[location[0]..];
        }

        private static byte[] EncodeReference(byte[] bytes, int itemSize, XISFCompressionTypeEnum compression, bool shuffle) {
            byte[] input = shuffle ? ShuffleReference(bytes, itemSize) : bytes;

            switch (compression) {
                case XISFCompressionTypeEnum.LZ4:
                    return EncodeLZ4(input, LZ4Level.L00_FAST);

                case XISFCompressionTypeEnum.LZ4HC:
                    return EncodeLZ4(input, LZ4Level.L06_HC);

                case XISFCompressionTypeEnum.ZLIB:
                    using (var output = new MemoryStream()) {
                        using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize)) {
                            zlib.Write(input, 0, input.Length);
                        }
                        return output.ToArray();
                    }

                case XISFCompressionTypeEnum.ZSTD:
                    using (var compressor = new ZstdSharp.Compressor(1)) {
                        return compressor.Wrap(input).ToArray();
                    }

                default:
                    return bytes;
            }
        }

        private static byte[] EncodeLZ4(byte[] input, LZ4Level level) {
            byte[] output = new byte[LZ4Codec.MaximumOutputSize(input.Length)];
            int length = LZ4Codec.Encode(input, 0, input.Length, output, 0, output.Length, level);
            return output[..length];
        }

        private static byte[] ShuffleReference(byte[] unshuffled, int itemSize) {
            byte[] shuffled = new byte[unshuffled.Length];
            int s = 0;
            for (int j = 0; j < itemSize; ++j) {
                for (int i = 0; i < unshuffled.Length / itemSize; ++i, ++s) {
                    shuffled[s] = unshuffled[(i * itemSize) + j];
                }
            }

            return shuffled;
        }

        private static byte[] UnshuffleReference(byte[] shuffled, int itemSize) {
            byte[] unshuffled = new byte[shuffled.Length];
            int s = 0;
            for (int j = 0; j < itemSize; ++j) {
                for (int i = 0; i < shuffled.Length / itemSize; ++i, ++s) {
                    unshuffled[(i * itemSize) + j] = shuffled[s];
                }
            }

            return unshuffled;
        }
    }
}
