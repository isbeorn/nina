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
using NUnit.Framework;
using System;
using System.IO;
using System.Linq;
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

        private static ushort[] CreatePixels(int width, int height) {
            var random = new Random(42);
            var pixels = new ushort[width * height];
            for (var i = 0; i < pixels.Length; i++) {
                pixels[i] = (ushort)random.Next(0, 65536);
            }
            return pixels;
        }
    }
}
