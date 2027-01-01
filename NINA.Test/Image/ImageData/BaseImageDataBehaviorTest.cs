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
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Image.FileFormat;
using NINA.Image.FileFormat.FITS;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.Test.Image.RawConverter;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.Test.Image.ImageData {

    [TestFixture]
    public class BaseImageDataBehaviorTest {

        /// <summary>
        /// Verifies supported-image detection is case-insensitive, recognizes raw formats, rejects unsupported extensions, and throws for missing files.
        /// </summary>
        [Test]
        public void FileIsSupported_RecognizesSupportedExtensionsAndGuardsMissingFiles() {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataBehaviorTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                string fits = Path.Combine(directory, "frame.FITS");
                string dng = Path.Combine(directory, "raw.DNG");
                string text = Path.Combine(directory, "notes.txt");
                File.WriteAllText(fits, string.Empty);
                File.WriteAllText(dng, string.Empty);
                File.WriteAllText(text, string.Empty);

                BaseImageData.FileIsSupported(fits).Should().BeTrue();
                BaseImageData.FileIsSupported(dng).Should().BeTrue();
                BaseImageData.FileIsSupported(text).Should().BeFalse();
                Action missing = () => BaseImageData.FileIsSupported(Path.Combine(directory, "missing.fit"));
                missing.Should().Throw<FileNotFoundException>();
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies every extension that FromFile loads is recognized, and nothing that only contains one of them.
        /// </summary>
        [TestCase("frame.gif", true)]
        [TestCase("frame.tif", true)]
        [TestCase("frame.tiff", true)]
        [TestCase("frame.jpg", true)]
        [TestCase("frame.jpeg", true)]
        [TestCase("frame.png", true)]
        [TestCase("frame.xisf", true)]
        [TestCase("frame.fit", true)]
        [TestCase("frame.fits", true)]
        [TestCase("frame.fts", true)]
        [TestCase("frame.fz", true)]
        [TestCase("frame.fits.fz", true)]
        [TestCase("frame.cr2", true)]
        [TestCase("frame.cr3", true)]
        [TestCase("frame.nef", true)]
        [TestCase("frame.raf", true)]
        [TestCase("frame.raw", true)]
        [TestCase("frame.pef", true)]
        [TestCase("frame.dng", true)]
        [TestCase("frame.arw", true)]
        [TestCase("frame.orf", true)]
        [TestCase("frame.rw2", true)]
        [TestCase("frame.fits.txt", false)]
        [TestCase("frame.cr2.tmp", false)]
        [TestCase("frame.fitsx", false)]
        [TestCase("fits", false)]
        [TestCase(@"night.fits\notes.txt", false)]
        public void FileIsSupported_MatchesTheExtensionsThatFromFileLoads(string fileName, bool expected) {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataBehaviorTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                string path = Path.Combine(directory, fileName);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, string.Empty);

                BaseImageData.FileIsSupported(path).Should().Be(expected);
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies upper case extensions are recognized and loaded in Turkish, which does not pair the letters I and i,
        /// and that every culture accepts the dotted capital I that Turkish upper casing creates.
        /// </summary>
        [TestCase("tr-TR", ".GIF")]
        [TestCase("tr-TR", ".TIF")]
        [TestCase("tr-TR", ".TIFF")]
        [TestCase("tr-TR", ".XISF")]
        [TestCase("tr-TR", ".FIT")]
        [TestCase("tr-TR", ".FITS")]
        [TestCase("tr-TR", ".T\u0130F")]
        [TestCase("tr-TR", ".F\u0130TS")]
        [TestCase("en-US", ".T\u0130F")]
        [TestCase("en-US", ".F\u0130TS")]
        public async Task FromFile_LoadsUpperCaseExtensionsInEveryCulture(string culture, string extension) {
            CultureInfo previousCulture = CultureInfo.CurrentCulture;
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataBehaviorTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                string path = Path.Combine(directory, "frame" + extension);
                await CreateFile(path);
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

                BaseImageData.FileIsSupported(path).Should().BeTrue();
                IImageData loaded = await BaseImageData.FromFile(path, 16, false, null, new ImageDataFactoryTestUtility().ImageDataFactory);

                loaded.Properties.Width.Should().Be(2);
                loaded.Properties.Height.Should().Be(2);
            } finally {
                CultureInfo.CurrentCulture = previousCulture;
                Directory.Delete(directory, recursive: true);
            }

            static async Task CreateFile(string path) {
                char format = Path.GetExtension(path)[1];
                if (format == 'G') {
                    var encoder = new GifBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(2, 2, 96, 96, PixelFormats.Gray8, null, new byte[4], 2)));
                    using var stream = File.Create(path);
                    encoder.Save(stream);
                    return;
                }

                var saveInfo = new FileSaveInfo {
                    FilePath = Path.GetDirectoryName(path),
                    FilePattern = "saved",
                    FileType = format switch {
                        'X' => FileTypeEnum.XISF,
                        'F' => FileTypeEnum.FITS,
                        _ => FileTypeEnum.TIFF
                    }
                };
                string saved = await CreateImageData(CreateMetadata(), hfr: double.NaN, detectedStars: -1).SaveToDisk(saveInfo, CancellationToken.None);
                File.Move(saved, path);
            }
        }

        /// <summary>
        /// Verifies raw file loading does not inherit the camera bit-scaling preference.
        /// </summary>
        [Test]
        public async Task FromFile_RawFilePassesBitScalingFalseToRawConverter() {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataBehaviorTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                string rawPath = Path.Combine(directory, "raw.DNG");
                File.WriteAllBytes(rawPath, new byte[] { 10, 20, 30 });

                bool? capturedBitScaling = null;
                var expectedImageData = Mock.Of<IImageData>();
                var rawConverter = new Mock<IRawConverter>();
                rawConverter
                    .Setup(x => x.Convert(
                        It.IsAny<MemoryStream>(),
                        12,
                        It.IsAny<bool>(),
                        "dng",
                        It.IsAny<ImageMetaData>(),
                        It.IsAny<CancellationToken>()))
                    .Callback<MemoryStream, int, bool, string, ImageMetaData, CancellationToken>(
                        (_, _, bitScaling, _, _, _) => capturedBitScaling = bitScaling)
                    .ReturnsAsync(expectedImageData);

                var loaded = await BaseImageData.FromFile(rawPath, 12, isBayered: true, rawConverter.Object, Mock.Of<IImageDataFactory>());

                loaded.Should().BeSameAs(expectedImageData);
                capturedBitScaling.Should().BeFalse();
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies the legacy RAWExposureData constructor keeps old callers on unscaled RAW conversion.
        /// </summary>
        [Test]
        public async Task RawExposureData_ObsoleteConstructorPassesBitScalingFalseToRawConverter() {
            bool? capturedBitScaling = null;
            var expectedImageData = Mock.Of<IImageData>();
            var rawConverter = new Mock<IRawConverter>();
            rawConverter
                .Setup(x => x.Convert(
                    It.IsAny<MemoryStream>(),
                    12,
                    It.IsAny<bool>(),
                    "dng",
                    It.IsAny<ImageMetaData>(),
                    It.IsAny<CancellationToken>()))
                .Callback<MemoryStream, int, bool, string, ImageMetaData, CancellationToken>(
                    (_, _, bitScaling, _, _, _) => capturedBitScaling = bitScaling)
                .ReturnsAsync(expectedImageData);

#pragma warning disable CS0618
            var exposureData = new RAWExposureData(
                rawConverter.Object,
                new byte[] { 10, 20, 30 },
                "dng",
                12,
                new ImageMetaData(),
                Mock.Of<IImageDataFactory>());
#pragma warning restore CS0618

            var imageData = await exposureData.ToImageData();

            imageData.Should().BeSameAs(expectedImageData);
            capturedBitScaling.Should().BeFalse();
        }

        /// <summary>
        /// Verifies image filename pattern data combines capture metadata and star analysis values without evaluating DateMinus12 near DateTime.MinValue.
        /// </summary>
        [Test]
        public void GetImagePatterns_UsesMetadataAndAnalysisWhileGuardingDateMinus12AtMinimumDate() {
            ImageMetaData metadata = CreateMetadata();
            metadata.Image.ExposureStart = DateTime.MinValue.AddHours(1);
            BaseImageData imageData = CreateImageData(metadata, hfr: 2.34, detectedStars: 42);

            ImagePatterns patterns = imageData.GetImagePatterns();
            string fileName = patterns.GetImageFileString(
                $"{ImagePatternKeys.ImageType}_{ImagePatternKeys.Filter}_{ImagePatternKeys.Binning}_{ImagePatternKeys.HFR}_{ImagePatternKeys.StarCount}_{ImagePatternKeys.DateMinus12}");

            fileName.Should().Be("LIGHT_Ha_2x2_2.34_42_");
        }

        /// <summary>
        /// Verifies raw saves prefer original RAW bytes while the native camera RAW option is enabled.
        /// </summary>
        [Test]
        public async Task SaveToDisk_RawDataUsesOriginalBytesWhenNativeRawSaveIsEnabled() {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataSaveTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                var imageArray = new ImageArray(new ushort[] { 1, 2, 3, 4 }, rawData: new byte[] { 10, 20, 30 }, rawType: "cr2");
                BaseImageData imageData = CreateImageData(CreateMetadata(), hfr: double.NaN, detectedStars: -1, imageArray);
                var saveInfo = new FileSaveInfo {
                    FilePath = directory,
                    FilePattern = "raw-frame",
                    FileType = FileTypeEnum.XISF,
                    SaveNativeCameraRaw = true
                };

                string savedPath = await imageData.SaveToDisk(saveInfo, CancellationToken.None, forceFileType: false);

                Path.GetExtension(savedPath).Should().Be(".cr2");
                File.ReadAllBytes(savedPath).Should().Equal(10, 20, 30);
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies the temperature of a DSLR, which only its RAW file contains, ends up in the file name. Swedish has another minus sign.
        /// </summary>
        [TestCase(23, "frame_23c_1.cr2")]
        [TestCase(0, "frame_0c_1.cr2")]
        [TestCase(-3, "frame_-3c_1.cr2")]
        [TestCase(null, "frame__1.cr2")]
        [SetCulture("sv-SE")]
        public async Task SaveToDisk_RawFileNameContainsTheSensorTemperature(int? temperature, string expectedName) {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataSaveTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                byte[] rawData = TestDng.CreateCanon(temperature);

                string savedPath = await SaveRawAsync(directory, $"frame_{ImagePatternKeys.SensorTemp}_1", rawData);

                savedPath.Should().Be(Path.Combine(directory, expectedName));
                File.ReadAllBytes(savedPath).Should().Equal(rawData);
                Directory.GetFiles(directory).Should().Equal(savedPath);
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies the sensor temperature can be a folder, which is left out for files without a temperature.
        /// </summary>
        [TestCase(23, @"23c\frame.cr2")]
        [TestCase(null, "frame.cr2")]
        public async Task SaveToDisk_SensorTemperatureOfRawFileAsFolder(int? temperature, string expectedName) {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataSaveTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                string savedPath = await SaveRawAsync(directory, $@"{ImagePatternKeys.SensorTemp}\frame", TestDng.CreateCanon(temperature));

                savedPath.Should().Be(Path.Combine(directory, expectedName));
                Directory.GetFileSystemEntries(directory).Should().ContainSingle();
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies a RAW file that LibRaw cannot open is saved without a temperature.
        /// </summary>
        [Test]
        public async Task SaveToDisk_UnknownRawFileIsSavedWithoutSensorTemperature() {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataSaveTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                string savedPath = await SaveRawAsync(directory, $"frame_{ImagePatternKeys.SensorTemp}_1", [1, 2, 3]);

                Path.GetFileName(savedPath).Should().Be("frame__1.cr2");
                File.ReadAllBytes(savedPath).Should().Equal(1, 2, 3);
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies a second RAW file with the same name gets a number like any other file instead of keeping the temperature placeholder.
        /// </summary>
        [Test]
        public async Task SaveToDisk_RawFileWithTakenNameGetsANumber() {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataSaveTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                string pattern = $"frame_{ImagePatternKeys.SensorTemp}_1";

                string first = await SaveRawAsync(directory, pattern, TestDng.CreateCanon(23));
                string second = await SaveRawAsync(directory, pattern, TestDng.CreateCanon(23));
                string third = await SaveRawAsync(directory, pattern, TestDng.CreateCanon(23));

                Path.GetFileName(first).Should().Be("frame_23c_1.cr2");
                Path.GetFileName(second).Should().Be("frame_23c_1(1).cr2");
                Path.GetFileName(third).Should().Be("frame_23c_1(2).cr2");
                Directory.GetFiles(directory).Should().BeEquivalentTo(first, second, third);
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies a RAW file that is written in several parts is complete.
        /// </summary>
        [TestCase(1)]
        [TestCase(1024 * 1024)]
        [TestCase((2 * 1024 * 1024) + 1)]
        public async Task SaveToDisk_RawFileIsComplete(int length) {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataSaveTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                byte[] rawData = new byte[length];
                new Random(length).NextBytes(rawData);

                string savedPath = await SaveRawAsync(directory, "frame", rawData);

                File.ReadAllBytes(savedPath).AsSpan().SequenceEqual(rawData).Should().BeTrue();
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies raw-capable camera data is saved in the selected file format when native RAW saving is disabled.
        /// </summary>
        [Test]
        public async Task SaveToDisk_RawDataUsesRequestedFileTypeWhenNativeRawSaveIsDisabled() {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataSaveTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                var imageArray = new ImageArray(new ushort[] { 1, 2, 3, 4 }, rawData: new byte[] { 10, 20, 30 }, rawType: "cr2");
                BaseImageData imageData = CreateImageData(CreateMetadata(), hfr: double.NaN, detectedStars: -1, imageArray);
                var saveInfo = new FileSaveInfo {
                    FilePath = directory,
                    FilePattern = "converted-frame",
                    FileType = FileTypeEnum.XISF,
                    SaveNativeCameraRaw = false
                };

                string savedPath = await imageData.SaveToDisk(saveInfo, CancellationToken.None, forceFileType: false);

                Path.GetExtension(savedPath).Should().Be(".xisf");
                File.Exists(savedPath).Should().BeTrue();
                File.ReadAllBytes(savedPath).Should().NotEqual(new byte[] { 10, 20, 30 });
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies a failed save removes the partial file it created, so that retries do not pile up broken files, and keeps files that were there before.
        /// </summary>
        [TestCase(FileTypeEnum.FITS, true, ".fits")]
        [TestCase(FileTypeEnum.TIFF, true, ".tif")]
        [TestCase(FileTypeEnum.XISF, true, ".xisf")]
        [TestCase(FileTypeEnum.RAW, true, ".cr2")]
        public async Task SaveToDisk_FailedSaveRemovesOnlyItsOwnPartialFile(FileTypeEnum fileType, bool legacyFitsWriter, string extension) {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataSaveTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                string existingFile = Path.Combine(directory, "frame" + extension);
                File.WriteAllText(existingFile, "existing");
                // Missing pixels and an invalid width make every writer fail, all but XISF after they created their file
                IImageArray pixels = new ImageArray(null);
                if (fileType == FileTypeEnum.RAW) {
                    var rawImage = new Mock<IImageArray>();
                    rawImage.SetupGet(x => x.RAWType).Returns("cr2");
                    // Available when the format is selected and missing when it is written
                    rawImage.SetupSequence(x => x.RAWData).Returns([1, 2, 3]).Returns((byte[])null!);
                    pixels = rawImage.Object;
                }

                BaseImageData imageData = CreateImageData(CreateMetadata(), hfr: double.NaN, detectedStars: -1, pixels, width: -1);
                var saveInfo = new FileSaveInfo {
                    FilePath = directory,
                    FilePattern = "frame",
                    FileType = fileType,
                    FITSUseLegacyWriter = legacyFitsWriter,
                    SaveNativeCameraRaw = fileType == FileTypeEnum.RAW
                };

                Func<Task> save = () => imageData.SaveToDisk(saveInfo, CancellationToken.None);

                await save.Should().ThrowAsync<Exception>();
                Directory.GetFiles(directory).Should().Equal(existingFile);
                File.ReadAllText(existingFile).Should().Be("existing");
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        private static IEnumerable<TestCaseData> InvalidMetadata() {
            var valid = new StringMetaDataHeader("GPS_STAT", "locked");

            yield return Case("no list", metadata => metadata.GenericHeaders = null, isGenericHeaderExpected: false);
            yield return Case("null entry", metadata => metadata.GenericHeaders = [null, valid]);
            yield return Case("null keyword", metadata => metadata.GenericHeaders = [new IntMetaDataHeader(null, 5, "comment"), valid]);
            yield return Case("null value and comment", metadata => metadata.GenericHeaders = [new StringMetaDataHeader("EMPTY", null, null), new IntMetaDataHeader("NUMBER", 5, null), valid]);
            yield return Case("invalid characters", metadata => metadata.GenericHeaders = [new StringMetaDataHeader("BAD\0KEY\n", "\u0001\uD800", "\u0002\uD800"), valid]);
            yield return Case("long keyword and value", metadata => metadata.GenericHeaders = [new StringMetaDataHeader(new string('K', 90), new string('V', 90), new string('C', 90)), valid]);
            yield return Case("no observer", metadata => { metadata.Observer = null; metadata.GenericHeaders = [valid]; });
            yield return Case("no image type", metadata => { metadata.Image.ImageType = null; metadata.GenericHeaders = [valid]; });

            static TestCaseData Case(string name, Action<ImageMetaData> change, bool isGenericHeaderExpected = true) {
                return new TestCaseData(change, isGenericHeaderExpected).SetArgDisplayNames(name);
            }
        }

        /// <summary>
        /// Verifies the pixels are always saved. A plugin that adds an invalid header must not cost the frames of a night.
        /// </summary>
        [TestCaseSource(nameof(InvalidMetadata))]
        public async Task SaveToDisk_InvalidMetadataDoesNotCostThePixels(Action<ImageMetaData> change, bool isGenericHeaderExpected) {
            string directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "BaseImageDataSaveTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try {
                var formats = new[] {
                    (Type: FileTypeEnum.FITS, UseLegacyWriter: false, Compression: FITSCompressionTypeEnum.NONE),
                    (Type: FileTypeEnum.FITS, UseLegacyWriter: false, Compression: FITSCompressionTypeEnum.RICE),
                    (Type: FileTypeEnum.FITS, UseLegacyWriter: true, Compression: FITSCompressionTypeEnum.NONE),
                    (Type: FileTypeEnum.XISF, UseLegacyWriter: true, Compression: FITSCompressionTypeEnum.NONE)
                };

                foreach (var format in formats) {
                    ImageMetaData metadata = CreateMetadata();
                    change(metadata);
                    var saveInfo = new FileSaveInfo {
                        FilePath = directory,
                        FilePattern = "frame",
                        FileType = format.Type,
                        FITSUseLegacyWriter = format.UseLegacyWriter,
                        FITSCompressionType = format.Compression
                    };

                    string file = await CreateImageData(metadata, hfr: double.NaN, detectedStars: -1).SaveToDisk(saveInfo, CancellationToken.None);

                    IImageData loaded = await BaseImageData.FromFile(file, 16, false, null, new ImageDataFactoryTestUtility().ImageDataFactory);
                    loaded.Data.FlatArray.Should().Equal([1, 2, 3, 4], $"of {format}");
                    if (metadata.Observer != null || !format.UseLegacyWriter) {
                        // The managed headers end at the first missing part of the metadata
                        loaded.MetaData.GenericHeaders.OfType<StringMetaDataHeader>().Any(x => x.Key == "GPS_STAT" && x.Value == "locked").Should().Be(isGenericHeaderExpected, $"of {format}");
                    }
                    Directory.GetFiles(directory).Should().Equal(file);
                    File.Delete(file);
                }
            } finally {
                Directory.Delete(directory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies FileSaveInfo carries the camera-scoped native RAW save preference into the image save layer.
        /// </summary>
        [Test]
        public void FileSaveInfo_CopiesNativeRawSaveSettingFromActiveProfile() {
            var profile = new NINA.Profile.Profile();
            profile.CameraSettings.SaveNativeCameraRaw = false;

            var profileService = new Mock<IProfileService>();
            profileService.SetupGet(x => x.ActiveProfile).Returns(profile);

            var saveInfo = new FileSaveInfo(profileService.Object);

            saveInfo.SaveNativeCameraRaw.Should().BeFalse();
        }

        /// <summary>
        /// Verifies rendered star detection forwards profile crop settings, annotation limits, and analysis updates to the pluggable behaviors.
        /// </summary>
        [Test]
        public async Task RenderedImage_DetectStarsBuildsParamsAnnotatesAndUpdatesAnalysis() {
            var analysis = new StarDetectionAnalysisStub();
            var detectionResult = new StarDetectionResult {
                AverageHFR = 1.23,
                DetectedStars = 5,
                StarList = new System.Collections.Generic.List<DetectedStar>()
            };
            StarDetectionParams? capturedParams = null;
            int capturedMaxStars = 0;

            var starDetection = new Mock<IStarDetection>();
            starDetection.Setup(x => x.CreateAnalysis()).Returns(analysis);
            starDetection
                .Setup(x => x.Detect(
                    It.IsAny<IRenderedImage>(),
                    It.IsAny<System.Windows.Media.PixelFormat>(),
                    It.IsAny<StarDetectionParams>(),
                    It.IsAny<IProgress<ApplicationStatus>>(),
                    It.IsAny<CancellationToken>()))
                .Callback<IRenderedImage, System.Windows.Media.PixelFormat, StarDetectionParams, IProgress<ApplicationStatus>, CancellationToken>(
                    (_, _, p, _, _) => capturedParams = p)
                .ReturnsAsync(detectionResult);

            var starAnnotator = new Mock<IStarAnnotator>();
            starAnnotator
                .Setup(x => x.GetAnnotatedImage(
                    It.IsAny<StarDetectionParams>(),
                    detectionResult,
                    It.IsAny<BitmapSource>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()))
                .Callback<StarDetectionParams, StarDetectionResult, BitmapSource, int, CancellationToken>(
                    (_, _, _, maxStars, _) => capturedMaxStars = maxStars)
                .ReturnsAsync((StarDetectionParams _, StarDetectionResult _, BitmapSource image, int _, CancellationToken _) => image);

            IProfileService profileService = CreateProfileService(innerCrop: 0.4, outerCrop: 0.8, brightestStars: 7, annotateUnlimitedStars: false);
            var imageData = new BaseImageData(
                new ushort[] { 1, 2, 3, 4 },
                width: 2,
                height: 2,
                bitDepth: 16,
                isBayered: false,
                metaData: CreateMetadata(),
                profileService,
                starDetection.Object,
                starAnnotator.Object);

            IRenderedImage rendered = imageData.RenderImage();
            IRenderedImage returned = await rendered.DetectStars(
                annotateImage: true,
                sensitivity: StarSensitivityEnum.High,
                noiseReduction: NoiseReductionEnum.Median);

            returned.Should().BeSameAs(rendered);
            capturedParams = capturedParams.Should().BeOfType<StarDetectionParams>().Subject;
            capturedParams.Sensitivity.Should().Be(StarSensitivityEnum.High);
            capturedParams.NoiseReduction.Should().Be(NoiseReductionEnum.Median);
            capturedParams.UseROI.Should().BeTrue();
            capturedParams.InnerCropRatio.Should().Be(0.4);
            capturedParams.OuterCropRatio.Should().Be(0.8);
            capturedParams.NumberOfAFStars.Should().Be(7);
            capturedMaxStars.Should().Be(200);
            starDetection.Verify(x => x.UpdateAnalysis(analysis, capturedParams, detectionResult), Times.Once);
            starAnnotator.Verify(x => x.GetAnnotatedImage(capturedParams, detectionResult, rendered.OriginalImage, 200, It.IsAny<CancellationToken>()), Times.Once);
        }

        private static BaseImageData CreateImageData(ImageMetaData metadata, double hfr, int detectedStars, IImageArray? imageArray = null, int width = 2) {
            var analysis = new StarDetectionAnalysisStub {
                HFR = hfr,
                DetectedStars = detectedStars
            };

            var starDetection = new Mock<IStarDetection>();
            starDetection.Setup(x => x.CreateAnalysis()).Returns(analysis);

            return new BaseImageData(
                imageArray ?? new ImageArray(new ushort[] { 1, 2, 3, 4 }),
                width: width,
                height: 2,
                bitDepth: 16,
                isBayered: false,
                metadata,
                profileService: null,
                starDetection: starDetection.Object,
                starAnnotator: Mock.Of<IStarAnnotator>());
        }

        private static Task<string> SaveRawAsync(string directory, string pattern, byte[] rawData) {
            var saveInfo = new FileSaveInfo {
                FilePath = directory,
                FilePattern = pattern,
                SaveNativeCameraRaw = true
            };

            return CreateImageData(CreateMetadata(), hfr: double.NaN, detectedStars: -1, new ImageArray([1, 2, 3, 4], rawData, "cr2"))
                .SaveToDisk(saveInfo, CancellationToken.None);
        }

        private static IProfileService CreateProfileService(double innerCrop, double outerCrop, int brightestStars, bool annotateUnlimitedStars) {
            var focuserSettings = new Mock<IFocuserSettings>();
            focuserSettings.SetupGet(x => x.AutoFocusInnerCropRatio).Returns(innerCrop);
            focuserSettings.SetupGet(x => x.AutoFocusOuterCropRatio).Returns(outerCrop);
            focuserSettings.SetupGet(x => x.AutoFocusUseBrightestStars).Returns(brightestStars);

            var imageSettings = new Mock<IImageSettings>();
            imageSettings.SetupGet(x => x.AnnotateUnlimitedStars).Returns(annotateUnlimitedStars);

            var profile = new Mock<IProfile>();
            profile.SetupGet(x => x.FocuserSettings).Returns(focuserSettings.Object);
            profile.SetupGet(x => x.ImageSettings).Returns(imageSettings.Object);

            var profileService = new Mock<IProfileService>();
            profileService.SetupGet(x => x.ActiveProfile).Returns(profile.Object);
            return profileService.Object;
        }

        private static ImageMetaData CreateMetadata() {
            var metadata = new ImageMetaData();
            metadata.Image.ImageType = "LIGHT";
            metadata.Image.ExposureTime = 120;
            metadata.Image.ExposureNumber = 7;
            metadata.Camera.BinX = 2;
            metadata.Camera.BinY = 2;
            metadata.FilterWheel.Filter = "Ha";
            metadata.Sequence.Title = "Night Plan";
            return metadata;
        }

        private class StarDetectionAnalysisStub : IStarDetectionAnalysis {
            public event PropertyChangedEventHandler? PropertyChanged {
                add { }
                remove { }
            }
            public double HFR { get; set; }
            public double FWHM { get; set; }
            public double Eccentricity { get; set; }
            public double HFRStDev { get; set; }
            public int DetectedStars { get; set; }
            public System.Collections.Generic.List<DetectedStar> StarList { get; set; } = new System.Collections.Generic.List<DetectedStar>();
        }
    }
}
