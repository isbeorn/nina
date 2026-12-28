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
