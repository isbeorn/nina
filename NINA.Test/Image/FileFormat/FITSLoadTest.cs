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
using NINA.Image.FileFormat.FITS;
using NINA.Image.Interfaces;
using NUnit.Framework;
using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Test.Image.FileFormat {

    [TestFixture]
    [NonParallelizable]
    public class FITSLoadTest {
        private string directory;
        private string tempDirectory;
        private string? previousTmp;
        private string? previousTemp;

        [SetUp]
        public void SetUp() {
            directory = Path.Combine(Path.GetTempPath(), "nina-fitsload-" + Guid.NewGuid().ToString("N"));
            tempDirectory = Path.Combine(directory, "temp");
            Directory.CreateDirectory(tempDirectory);

            previousTmp = Environment.GetEnvironmentVariable("TMP");
            previousTemp = Environment.GetEnvironmentVariable("TEMP");
            Environment.SetEnvironmentVariable("TMP", tempDirectory);
            Environment.SetEnvironmentVariable("TEMP", tempDirectory);
        }

        [TearDown]
        public void TearDown() {
            Environment.SetEnvironmentVariable("TMP", previousTmp);
            Environment.SetEnvironmentVariable("TEMP", previousTemp);
            try {
                Directory.Delete(directory, true);
            } catch (IOException) {
            } catch (UnauthorizedAccessException) {
            }
        }

        [Test]
        public async Task Load_UndecodableCompressedFile_LeavesNoTempFileAndNoOpenHandle() {
            var path = CreateUndecodableFile();

            Func<Task> load = () => FITS.Load(new Uri(path), false, new ImageDataFactoryTestUtility().ImageDataFactory, CancellationToken.None);

            (await load.Should().ThrowAsync<CfitsioNative.cfitsioException>()).Which.Op.Should().Be("fits_img_decompress");
            Directory.GetFiles(tempDirectory).Should().BeEmpty();
            File.Delete(path);
            File.Exists(path).Should().BeFalse();
        }

        [Test]
        public void Reader_UndecodableCompressedFile_LeavesNoTempFileAndNoOpenHandle() {
            var path = CreateUndecodableFile();

            Action open = () => new CFitsioFITSReader(path).Dispose();

            open.Should().Throw<CfitsioNative.cfitsioException>().Which.Op.Should().Be("fits_img_decompress");
            Directory.GetFiles(tempDirectory).Should().BeEmpty();
            File.Delete(path);
            File.Exists(path).Should().BeFalse();
        }

        [Test]
        public async Task Load_ImageWithThreeAxes_ReturnsTheFirstPlane() {
            var path = Path.Combine(directory, "cube.fits");
            var pixels = CreatePixels(20, 10 * 3);
            CfitsioNative.fits_create_diskfile(out var file, path, out var status);
            CfitsioNative.fits_create_img(file, CfitsioNative.BITPIX.USHORT_IMG, 3, new[] { 20, 10, 3 }, out status);
            CfitsioNative.fits_write_img(file, CfitsioNative.DATATYPE.TUSHORT, 1, pixels.Length, pixels, out status);
            CfitsioNative.fits_close_file(file, out status);
            CfitsioNative.CheckStatus("write cube", status);

            var image = await FITS.Load(new Uri(path), false, new ImageDataFactoryTestUtility().ImageDataFactory, CancellationToken.None);

            image.Data.FlatArray.Should().Equal(pixels.Take(20 * 10));
        }

        [TestCase(CfitsioNative.COMPRESSION.RICE_1, 201, 103, 1)]
        [TestCase(CfitsioNative.COMPRESSION.GZIP_1, 201, 103, 1)]
        [TestCase(CfitsioNative.COMPRESSION.GZIP_2, 201, 103, 1)]
        [TestCase(CfitsioNative.COMPRESSION.HCOMPRESS_1, 201, 103, 1)]
        [TestCase(CfitsioNative.COMPRESSION.PLIO_1, 201, 103, 1)]
        [TestCase(CfitsioNative.COMPRESSION.NOCOMPRESS, 201, 103, 1)]
        [TestCase(CfitsioNative.COMPRESSION.RICE_1, 1, 1, 1)]
        // Three planes are more than the preallocated memory holds, so cfitsio has to grow it
        [TestCase(CfitsioNative.COMPRESSION.RICE_1, 1200, 900, 3)]
        public async Task Load_CompressedFile_MatchesTheSameImageDecompressedOnDisk(CfitsioNative.COMPRESSION compression, int width, int height, int planes) {
            var pixels = CreatePixels(width, height * planes);
            if (compression == CfitsioNative.COMPRESSION.PLIO_1) {
                for (var i = 0; i < pixels.Length; i++) {
                    pixels[i] = (ushort)(pixels[i] % 4096);
                }
            }
            var compressed = Path.Combine(directory, "compressed.fits");
            var plain = Path.Combine(directory, "plain.fits");
            WriteCompressed(compressed, pixels, width, height, compression, planes);
            DecompressOnDisk(compressed, plain);

            var expected = await Load(plain);
            var actual = await Load(compressed);

            actual.Data.FlatArray.Should().Equal(expected.Data.FlatArray);
            actual.Properties.Width.Should().Be(width);
            actual.Properties.Height.Should().Be(height);
            actual.MetaData.GenericHeaders.Should().BeEquivalentTo(expected.MetaData.GenericHeaders, o => o.WithStrictOrdering().RespectingRuntimeTypes());
            actual.MetaData.Camera.Name.Should().Be("Camera 'A' one");
            Directory.GetFiles(tempDirectory).Should().BeEmpty();
        }

        [TestCase(CfitsioNative.COMPRESSION.NOCOMPRESS)]
        [TestCase(CfitsioNative.COMPRESSION.RICE_1)]
        public async Task Load_PathWithNonAsciiCharacters_LoadsPixels(CfitsioNative.COMPRESSION compression) {
            var pixels = CreatePixels(64, 32);
            var source = Path.Combine(directory, "source.fits");
            var target = Path.Combine(directory, "M31 \u00e4\u00f6\u00fc \u65e5\u672c \u03b1.fits");
            WriteCompressed(source, pixels, 64, 32, compression);
            File.Move(source, target);

            var image = await Load(target);

            image.Data.FlatArray.Should().Equal(pixels);
        }

        [TestCase(CfitsioNative.COMPRESSION.NOCOMPRESS)]
        [TestCase(CfitsioNative.COMPRESSION.RICE_1)]
        public async Task Load_TruncatedFile_Throws(CfitsioNative.COMPRESSION compression) {
            // The file is incomplete, so it has to be rejected before cfitsio reads the pixels
            if (await IsolatedTestProcess.RunCurrentTest()) return;

            var path = Path.Combine(directory, "truncated.fits");
            var pixels = CreatePixels(1200, 900);
            WriteCompressed(path, pixels, 1200, 900, compression);
            var bytes = File.ReadAllBytes(path);
            var dataEnd = DataEnd(bytes);

            foreach (var length in new[] { bytes.Length / 2, dataEnd - 1 }) {
                File.WriteAllBytes(path, bytes[..length]);

                await FluentActions.Awaiting(() => Load(path)).Should().ThrowAsync<IOException>().WithMessage("*incomplete*");
            }

            // Only the padding of the last block is missing
            File.WriteAllBytes(path, bytes[..dataEnd]);

            (await Load(path)).Data.FlatArray.Should().Equal(pixels);
        }

        [TestCase(CfitsioNative.COMPRESSION.NOCOMPRESS)]
        [TestCase(CfitsioNative.COMPRESSION.GZIP_1)]
        [TestCase(CfitsioNative.COMPRESSION.GZIP_2)]
        public async Task Load_FileWithoutPadding_LoadsPixels(CfitsioNative.COMPRESSION compression) {
            // cfitsio reads whole blocks, so the file has to be rejected before
            if (await IsolatedTestProcess.RunCurrentTest()) return;

            var path = Path.Combine(directory, "unpadded.fits");
            var pixels = WriteUnpadded(path, compression);

            (await Load(path)).Data.FlatArray.Should().Equal(pixels);
        }

        [Test]
        public async Task Load_EmptyFile_Throws() {
            var path = Path.Combine(directory, "empty.fits");
            File.WriteAllBytes(path, []);

            Func<Task> load = () => Load(path);

            (await load.Should().ThrowAsync<CfitsioNative.cfitsioException>()).Which.Op.Should().Be("fits_open_memory");
        }

        private static Task<IImageData> Load(string path) {
            return FITS.Load(new Uri(path), false, new ImageDataFactoryTestUtility().ImageDataFactory, CancellationToken.None);
        }

        private static void DecompressOnDisk(string compressed, string plain) {
            CfitsioNative.fits_open_diskfile(out var source, compressed, CfitsioNative.IOMODE.READONLY, out var status);
            CfitsioNative.CheckStatus("fits_open_diskfile", status);
            // An uncompressed image is in the primary HDU, a compressed one in the last
            CfitsioNative.fits_get_num_hdus(source, out var count, out status);
            CfitsioNative.fits_movabs_hdu(source, count, out _, out status);
            CfitsioNative.CheckStatus("fits_movabs_hdu", status);
            if (CfitsioNative.fits_is_compressed_image(source, out status) > 0) {
                CfitsioNative.fits_create_diskfile(out var target, plain, out status);
                CfitsioNative.fits_img_decompress(source, target, out status);
                CfitsioNative.CheckStatus("fits_img_decompress", status);
                CfitsioNative.fits_close_file(target, out status);
            } else {
                File.Copy(compressed, plain);
            }
            CfitsioNative.fits_close_file(source, out status);
        }

        // Every tile claims to be 4 bytes long, which the RICE decoder rejects. The file is complete, as a
        // truncated one is rejected before it reaches the decoder
        private string CreateUndecodableFile() {
            var path = Path.Combine(directory, "undecodable.fits");
            var pixels = CreatePixels(200, 100);
            WriteCompressed(path, pixels, 200, 100, CfitsioNative.COMPRESSION.RICE_1);

            var bytes = File.ReadAllBytes(path);
            var extensionHeader = bytes.AsSpan().IndexOf("XTENSION"u8);
            var end = extensionHeader + bytes.AsSpan(extensionHeader).IndexOf("END     "u8);
            var table = (end / 2880 + 1) * 2880;
            for (var row = 0; row < 100; row++) {
                BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(table + row * 8), 4);
            }
            File.WriteAllBytes(path, bytes);
            return path;
        }

        /// <summary>
        /// Position behind the last data byte of the last HDU, which the file is padded from to a full block
        /// </summary>
        private static int DataEnd(byte[] bytes) {
            var header = Math.Max(0, bytes.AsSpan().IndexOf("XTENSION"u8));
            var end = header;
            while (!bytes.AsSpan(end, 8).SequenceEqual("END     "u8)) {
                end += 80;
            }

            var cards = Enumerable.Range(0, (end - header) / 80)
                .Select(i => Encoding.ASCII.GetString(bytes, header + i * 80, 80))
                .Where(card => card[8] == '=')
                .ToDictionary(card => card[..8].TrimEnd(), card => card[10..].Split('/')[0].Trim());
            var parameterCount = cards.TryGetValue("PCOUNT", out var value) ? int.Parse(value) : 0;
            var count = int.Parse(cards["NAXIS1"]) * int.Parse(cards["NAXIS2"]);

            return (end / 2880 + 1) * 2880 + Math.Abs(int.Parse(cards["BITPIX"])) / 8 * (parameterCount + count);
        }

        /// <summary>
        /// Writes a file without the padding of its last block. The height is chosen so that the file ends shortly
        /// before a memory page does and most of the last block is missing
        /// </summary>
        private static ushort[] WriteUnpadded(string path, CfitsioNative.COMPRESSION compression) {
            var random = new Random(7);
            for (var height = 900; ; height++) {
                // Compressible like a sky background
                var pixels = Enumerable.Range(0, 1200 * height).Select(i => (ushort)(300 + i % 1200 / 4 + random.Next(60))).ToArray();
                File.Delete(path);
                WriteCompressed(path, pixels, 1200, height, compression);
                var bytes = File.ReadAllBytes(path);
                var dataEnd = DataEnd(bytes);
                if (dataEnd % 2880 is > 0 and < 880 && dataEnd % 4096 > 3500 && dataEnd % 4096 < 4000) {
                    File.WriteAllBytes(path, bytes[..dataEnd]);
                    return pixels;
                }
            }
        }

        private static ushort[] CreatePixels(int width, int height) {
            var random = new Random(42);
            var pixels = new ushort[width * height];
            for (var i = 0; i < pixels.Length; i++) {
                pixels[i] = (ushort)random.Next(0, 65536);
            }
            return pixels;
        }

        private static void WriteCompressed(string path, ushort[] pixels, int width, int height, CfitsioNative.COMPRESSION compression, int planes = 1) {
            CfitsioNative.fits_create_diskfile(out var file, path, out var status);
            CfitsioNative.CheckStatus("fits_create_diskfile", status);
            if (compression != CfitsioNative.COMPRESSION.NOCOMPRESS) {
                CfitsioNative.fits_set_compression_type(file, compression, out status);
                CfitsioNative.CheckStatus("fits_set_compression_type", status);
            }
            var axes = planes == 1 ? new[] { width, height } : new[] { width, height, planes };
            CfitsioNative.fits_create_img(file, CfitsioNative.BITPIX.USHORT_IMG, axes.Length, axes, out status);
            CfitsioNative.CheckStatus("fits_create_img", status);
            CfitsioNative.fits_write_img(file, CfitsioNative.DATATYPE.TUSHORT, 1, pixels.Length, pixels, out status);
            CfitsioNative.CheckStatus("fits_write_img", status);

            CfitsioNative.fits_write_key_str(file, "INSTRUME", "Camera 'A' one", "a string", out status);
            CfitsioNative.fits_write_key_str(file, "USERSTR", "", "an empty string", out status);
            CfitsioNative.fits_update_key_lng(file, "USERINT", -5, "an integer", out status);
            var number = 1.25;
            CfitsioNative.fits_update_key_dbl(file, "USERDBL", ref number, "a number", out status);
            CfitsioNative.fits_update_key_log(file, "USERBOOL", 1, "a flag", out status);
            for (var i = 0; i < 60; i++) {
                CfitsioNative.fits_update_key_lng(file, "KEY" + i, i, "filler", out status);
            }
            CfitsioNative.CheckStatus("fits_update_key", status);

            CfitsioNative.fits_close_file(file, out status);
            CfitsioNative.CheckStatus("fits_close_file", status);
        }
    }
}
