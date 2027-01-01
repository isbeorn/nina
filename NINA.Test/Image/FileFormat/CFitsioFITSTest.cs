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
using NINA.Core.Enum;
using NINA.Image.FileFormat;
using NINA.Image.FileFormat.FITS;
using NINA.Image.ImageData;

namespace NINA.Test.Image.FileFormat {

    [TestFixture]
    public class CFitsioFITSTest {
        private string directory = null!;

        [SetUp]
        public void CreateDirectory() {
            directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, nameof(CFitsioFITSTest), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
        }

        [TearDown]
        public void DeleteDirectory() {
            Directory.Delete(directory, recursive: true);
        }

        /// <summary>
        /// Verifies float pixels are handed to cfitsio as floats and stored unchanged.
        /// </summary>
        [Test]
        public void FloatPixels_AreStoredUnchanged() {
            string file = Path.Combine(directory, "float.fits");
            float[] pixels = { 0f, 0.25f, 0.5f, 1f, -3.5f, 1234.5f };

            var sut = new CFitsioFITS(file, pixels, width: 3, height: 2);
            sut.Close();

            using var reader = new CFitsioFITSReader(file);
            reader.BitPix.Should().Be(CfitsioNative.BITPIX.FLOAT_IMG);
            reader.ReadAllPixelsAsFloat().Should().Equal(pixels);
        }

        /// <summary>
        /// Verifies a constructor that throws leaves no open file handle behind, because the caller never gets an instance to close.
        /// </summary>
        [Test]
        public void FailedConstructor_ReleasesTheFile() {
            string file = Path.Combine(directory, "failed.fits");

            Action create = () => _ = new CFitsioFITS(file, new ushort[4], width: -1, height: 4);

            create.Should().Throw<CfitsioNative.cfitsioException>().Which.Op.Should().Be("fits_create_img");
            Action delete = () => File.Delete(file);
            delete.Should().NotThrow();
        }

        /// <summary>
        /// Verifies latitude, longitude and site do not depend on elevation and observer name, same as in the FITS and XISF headers written without cfitsio.
        /// </summary>
        [Test]
        public void PopulateHeaderCards_WritesObserverLocationFieldsIndependently() {
            var location = new ImageMetaData();
            location.Observer.Latitude = 47.1234;
            location.Observer.Longitude = 11.5678;
            location.Observer.Site = "High Meadow";

            var elevationAndName = new ImageMetaData();
            elevationAndName.Observer.Elevation = 1420;
            elevationAndName.Observer.Name = "Observer";

            WriteAndReadHeader(location).Should()
                .Contain("SITELAT", "47.1234")
                .And.Contain("SITELONG", "11.5678")
                .And.Contain("SITENAME", "High Meadow")
                .And.NotContainKeys("SITEELEV", "OBSERVER");
            WriteAndReadHeader(elevationAndName).Should()
                .ContainKeys("SITEELEV", "OBSERVER")
                .And.NotContainKeys("SITELAT", "SITELONG", "SITENAME");
        }

        /// <summary>
        /// Verifies saved files do not depend on the header being written before the pixels. The number of cards is varied so that the end of the header and
        /// the checksum cards fall on every position of a header block. Keywords that describe the data must not change how the pixels are stored.
        /// </summary>
        [Test]
        public async Task SaveToDisk_EqualsFileWithHeaderAddedAfterThePixels([Values] FITSCompressionTypeEnum compression) {
            const int width = 32;
            const int height = 24;
            var pixels = Enumerable.Range(0, width * height).Select(i => (ushort)(i * 7)).ToArray();
            var headers = Enumerable.Range(0, 37)
                .Select(count => Enumerable.Range(0, count).Select(i => (IGenericMetaDataHeader)new IntMetaDataHeader("GEN" + i, i)).ToList())
                .Append([new DoubleMetaDataHeader("BSCALE", 2)])
                .Append([new IntMetaDataHeader("pcount", 5)])
                .Append([new IntMetaDataHeader("ZBITPIX", 32)])
                .Append([new StringMetaDataHeader("TFORM1", "1PB(9)")])
                .Append([new BoolMetaDataHeader("HIERARCH ZIMAGE", false)])
                .Append([new IntMetaDataHeader("hierarch zbitpix", 32)]);

            foreach (var genericHeaders in headers) {
                var metaData = new ImageMetaData { GenericHeaders = genericHeaders };
                string expectedFile = Path.Combine(directory, "expected.fits");
                var expected = new CFitsioFITS(expectedFile, pixels, width, height, ToNative(compression));
                expected.PopulateHeaderCards(metaData);
                expected.Close();

                string file = await new ImageDataFactoryTestUtility().ImageDataFactory
                    .CreateBaseImageData(pixels, width, height, 16, false, metaData)
                    .SaveToDisk(new FileSaveInfo {
                        FilePath = directory,
                        FilePattern = "saved",
                        FileType = FileTypeEnum.FITS,
                        FITSUseLegacyWriter = false,
                        FITSCompressionType = compression
                    }, CancellationToken.None);

                ReadWithoutChecksum(file).AsSpan().SequenceEqual(ReadWithoutChecksum(expectedFile)).Should()
                    .BeTrue($"the file with the headers [{string.Join(", ", genericHeaders.Select(x => x.Key))}] should not depend on the write order");
                File.Delete(file);
                File.Delete(expectedFile);
            }
        }

        private static CfitsioNative.COMPRESSION ToNative(FITSCompressionTypeEnum compression) {
            return compression switch {
                FITSCompressionTypeEnum.RICE => CfitsioNative.COMPRESSION.RICE_1,
                FITSCompressionTypeEnum.PLIO => CfitsioNative.COMPRESSION.PLIO_1,
                FITSCompressionTypeEnum.HCOMPRESS => CfitsioNative.COMPRESSION.HCOMPRESS_1,
                FITSCompressionTypeEnum.GZIP1 => CfitsioNative.COMPRESSION.GZIP_1,
                FITSCompressionTypeEnum.GZIP2 => CfitsioNative.COMPRESSION.GZIP_2,
                _ => CfitsioNative.COMPRESSION.NOCOMPRESS
            };
        }

        /// <summary>
        /// The comments of both checksum cards contain the current time and CHECKSUM covers them
        /// </summary>
        private static byte[] ReadWithoutChecksum(string file) {
            byte[] bytes = File.ReadAllBytes(file);
            for (int i = 0; i < bytes.Length; i += FITS.HEADERCARDSIZE) {
                var card = bytes.AsSpan(i, FITS.HEADERCARDSIZE);
                if (card.StartsWith("CHECKSUM= '"u8)) {
                    card.Clear();
                } else if (card.StartsWith("DATASUM = '"u8)) {
                    card[card.IndexOf((byte)'/')..].Clear();
                }
            }

            return bytes;
        }

        private Dictionary<string, string> WriteAndReadHeader(ImageMetaData metaData) {
            string file = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".fits");
            var fits = new CFitsioFITS(file, new ushort[4], width: 2, height: 2);
            fits.PopulateHeaderCards(metaData);
            fits.Close();

            using var reader = new CFitsioFITSReader(file);
            return reader.ReadHeader().HeaderCards.ToDictionary(x => x.Key, x => x.OriginalValue);
        }
    }
}
