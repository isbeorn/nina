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
using K4os.Compression.LZ4;
using NINA.Image.FileFormat.XISF;
using NINA.Image.Interfaces;
using NUnit.Framework;
using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Test.Image.FileFormat {

    [TestFixture]
    public class XISFLoadTest {
        private string path;

        [SetUp]
        public void SetUp() {
            path = Path.Combine(Path.GetTempPath(), "nina-xisfload-" + Guid.NewGuid().ToString("N") + ".xisf");
        }

        [TearDown]
        public void TearDown() {
            File.Delete(path);
        }

        [Test]
        public async Task Load_UInt16_ReturnsTheStoredPixels(
                [Values("none", "lz4", "lz4hc", "zlib", "zstd")] string codec,
                [Values(false, true)] bool shuffle,
                [Values(1, 3, 16, 17, 561)] int count) {
            var payload = CreatePayload(count * 2);
            WriteFile("UInt16", count, payload, codec, shuffle ? 2 : 0, payload.Length);

            var image = await Load();

            image.Data.FlatArray.Should().Equal(MemoryMarshal.Cast<byte, ushort>(payload).ToArray());
        }

        [Test]
        public async Task Load_CompressedSampleFormats_MatchTheUncompressedFile(
                [Values("UInt8:1", "UInt32:4", "UInt64:8", "Float32:4", "Float64:8")] string format,
                [Values("lz4", "zlib", "zstd")] string codec,
                [Values(false, true)] bool shuffle) {
            var sampleFormat = format.Split(':')[0];
            var itemSize = int.Parse(format.Split(':')[1]);
            var payload = CreatePayload(77 * itemSize);
            WriteFile(sampleFormat, 77, payload, null, 0, payload.Length);
            var expected = (await Load()).Data.FlatArray;

            WriteFile(sampleFormat, 77, payload, codec, shuffle ? itemSize : 0, payload.Length);
            var image = await Load();

            image.Data.FlatArray.Should().HaveCount(77).And.Equal(expected);
        }

        // zlib and zstd take what the data contains, LZ4 fills the declared size and leaves the rest zero
        [TestCase("zlib", false, -4, 16)]
        [TestCase("zlib", false, -32, 16)]
        [TestCase("zlib", true, 4, 16)]
        [TestCase("zstd", false, 4, 16)]
        [TestCase("zstd", true, 4, 16)]
        [TestCase("zlib", false, 4, 16)]
        [TestCase("lz4", false, 4, 18)]
        public async Task Load_DeclaredSizeDiffersFromData_KeepsTheExistingResult(string codec, bool shuffle, int difference, int expectedCount) {
            var payload = CreatePayload(32);
            WriteFile("UInt16", 16, payload, codec, shuffle ? 2 : 0, payload.Length + difference);
            var expected = new ushort[expectedCount];
            MemoryMarshal.Cast<byte, ushort>(payload).CopyTo(expected);

            var image = await Load();

            image.Data.FlatArray.Should().Equal(expected);
        }

        [Test]
        public async Task Load_OddNumberOfBytesForUInt16_Throws([Values("none", "zlib")] string codec) {
            WriteFile("UInt16", 2, CreatePayload(5), codec, 0, 5);

            Func<Task> load = Load;

            await load.Should().ThrowAsync<ArgumentException>();
        }

        [TestCase("zlib", typeof(InvalidDataException))]
        [TestCase("zstd", typeof(ZstdSharp.ZstdException))]
        public async Task Load_CorruptData_Throws(string codec, Type exception) {
            WriteFile("UInt16", 16, CreatePayload(32), null, 0, 32, compressionAttribute: $"{codec}:32");

            Func<Task> load = Load;

            (await load.Should().ThrowAsync<Exception>()).Which.Should().BeOfType(exception);
        }

        private Task<IImageData> Load() {
            return XISF.Load(new Uri(path), false, new ImageDataFactoryTestUtility().ImageDataFactory, CancellationToken.None);
        }

        private static byte[] CreatePayload(int length) {
            var random = new Random(length);
            var payload = new byte[length];
            for (var i = 0; i < length; i++) {
                // Compressible but not constant
                payload[i] = (byte)(i % 3 == 0 ? random.Next(256) : i / 7);
            }
            return payload;
        }

        private void WriteFile(string sampleFormat, int width, byte[] payload, string? codec, int shuffleItemSize, int declaredSize, string? compressionAttribute = null) {
            var block = payload;
            if (codec != null && codec != "none") {
                block = Compress(codec, shuffleItemSize > 0 ? XISFData.Shuffle(payload, shuffleItemSize) : payload);
                compressionAttribute = shuffleItemSize > 0 ? $"{codec}+sh:{declaredSize}:{shuffleItemSize}" : $"{codec}:{declaredSize}";
            }

            const int start = 4096;
            var compression = compressionAttribute == null ? "" : $" compression=\"{compressionAttribute}\"";
            var checksum = Convert.ToHexString(SHA1.HashData(block)).ToLowerInvariant();
            var xml = Encoding.UTF8.GetBytes($"<xisf version=\"1.0\"><Image geometry=\"{width}:1:1\" sampleFormat=\"{sampleFormat}\" checksum=\"sha-1:{checksum}\" location=\"attachment:{start}:{block.Length}\"{compression} /></xisf>");

            using var file = File.Create(path);
            file.Write("XISF0100"u8);
            file.Write(BitConverter.GetBytes(xml.Length));
            file.Write(new byte[4]);
            file.Write(xml);
            file.Position = start;
            file.Write(block);
        }

        private static byte[] Compress(string codec, byte[] data) {
            switch (codec) {
                case "lz4":
                case "lz4hc":
                    var encoded = new byte[LZ4Codec.MaximumOutputSize(data.Length)];
                    var length = LZ4Codec.Encode(data, encoded, codec == "lz4" ? LZ4Level.L00_FAST : LZ4Level.L06_HC);
                    return encoded.AsSpan(0, length).ToArray();

                case "zlib":
                    using (var target = new MemoryStream()) {
                        using (var zlib = new ZLibStream(target, CompressionLevel.SmallestSize)) {
                            zlib.Write(data);
                        }
                        return target.ToArray();
                    }

                default:
                    using (var compressor = new ZstdSharp.Compressor(1)) {
                        return compressor.Wrap(data).ToArray();
                    }
            }
        }
    }
}
