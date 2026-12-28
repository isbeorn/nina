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
using NUnit.Framework;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Test.Image.RawConverter {

    [TestFixture]
    public class RawBytesStreamTest {

        [Test]
        public async Task RawFileAndExposure_GiveTheConverterExactlyTheFileContent() {
            var path = Path.Combine(Path.GetTempPath(), "nina-raw-" + Guid.NewGuid().ToString("N") + ".cr2");
            var content = new byte[100_000];
            new Random(1).NextBytes(content);
            File.WriteAllBytes(path, content);
            var converter = new CapturingConverter();
            var factory = new ImageDataFactoryTestUtility().ImageDataFactory;

            try {
                await BaseImageData.FromFile(path, 14, false, converter, factory);
                converter.Content.Should().Equal(content);
                converter.Length.Should().Be(content.Length);

                var exposure = new RAWExposureData(converter, content, "cr2", 14, false, new ImageMetaData(), factory);
                await exposure.ToImageData();
                converter.Content.Should().Equal(content);
                converter.Position.Should().Be(0);
            } finally {
                File.Delete(path);
            }
        }

        [Test]
        public async Task RawFile_LoadsWhenItIsReadOnlyAndOpenElsewhere() {
            var path = Path.Combine(Path.GetTempPath(), "nina-raw-" + Guid.NewGuid().ToString("N") + ".cr2");
            File.WriteAllBytes(path, [1, 2, 3]);
            File.SetAttributes(path, FileAttributes.ReadOnly);
            var converter = new CapturingConverter();

            try {
                using var otherReader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                await BaseImageData.FromFile(path, 14, false, converter, new ImageDataFactoryTestUtility().ImageDataFactory);

                converter.Content.Should().Equal(1, 2, 3);
            } finally {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
        }

        private sealed class CapturingConverter : IRawConverter {
            public byte[] Content { get; private set; } = [];
            public long Length { get; private set; }
            public long Position { get; private set; }

            public Task<IImageData> Convert(MemoryStream s, int bitDepth, bool bitScaling, string rawType, ImageMetaData metaData, CancellationToken token = default) {
                Position = s.Position;
                Length = s.Length;
                Content = s.ToArray();
                return Task.FromResult<IImageData>(default!);
            }
        }
    }
}
