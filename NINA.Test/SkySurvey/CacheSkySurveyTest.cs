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
using NINA.Astrometry;
using NINA.Core.Enum;
using NINA.WPF.Base.SkySurvey;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace NINA.Test.SkySurvey {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public class CacheSkySurveyTest {
        private string cachePath;

        [SetUp]
        public void SetUp() {
            cachePath = Path.Combine(TestContext.CurrentContext.WorkDirectory, "SkySurveyCacheTests", Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown() {
            if (Directory.Exists(cachePath)) {
                Directory.Delete(cachePath, true);
            }
        }

        /// <summary>
        /// Verifies that a new cache initializes its directory and CacheInfo.xml with an ImageCacheInfo root.
        /// This protects first-run framing assistant behavior on a clean profile or cache folder.
        /// </summary>
        [Test]
        public void Constructor_WhenCacheDoesNotExist_CreatesCacheDirectoryAndInfoFile() {
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);

            Directory.Exists(cachePath).Should().BeTrue();
            File.Exists(Path.Combine(cachePath, "CacheInfo.xml")).Should().BeTrue();
            cache.Cache.Name.LocalName.Should().Be("ImageCacheInfo");
            cache.Cache.Elements("Image").Should().BeEmpty();
        }

        /// <summary>
        /// Verifies backward compatibility for v1.6.0.2 cache entries that do not contain Id or Source attributes.
        /// This preserves old user cache files by assigning stable runtime attributes based on the legacy rotation heuristic.
        /// </summary>
        [Test]
        public void Constructor_WithLegacyCacheInfo_AddsMissingIdAndSourceAttributes() {
            Directory.CreateDirectory(cachePath);
            XElement cacheInfo = new XElement("ImageCacheInfo",
                CreateLegacyCacheImageElement("legacy-nasa.jpg", "0"),
                CreateLegacyCacheImageElement("legacy-file.jpg", "13.5"));
            cacheInfo.Save(Path.Combine(cachePath, "CacheInfo.xml"));

            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            XElement[] images = cache.Cache.Elements("Image").ToArray();

            images.Should().HaveCount(2);
            foreach (XElement image in images) {
                Guid.TryParse(image.Attribute("Id")?.Value, out Guid parsedId).Should().BeTrue();
                parsedId.Should().NotBeEmpty();
            }
            images[0].Attribute("Source")?.Value.Should().Be("NASASkySurvey");
            images[1].Attribute("Source")?.Value.Should().Be(nameof(FileSkySurvey));
        }

        /// <summary>
        /// Verifies that saving a survey image writes the original image, all thumbnail sizes, and invariant-culture metadata.
        /// This protects cache reuse across locales and ensures the image pyramid needed by the framing overlay is present.
        /// </summary>
        [Test]
        public void SaveImageToCache_NewImage_WritesImageFilesAndMetadata() {
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            SkySurveyImage image = CreateSkySurveyImage("Target: M 42?", 5.123456789, -0.00004, 90.5, 120.25, 80.75, "NASASkySurvey");

            XElement element = cache.SaveImageToCache(image);
            string fileName = element.Attribute("FileName")!.Value;
            string imagePath = Path.Combine(cachePath, fileName);

            element.Attribute("Id")!.Value.Should().Be(image.Id.ToString());
            element.Attribute("RA")!.Value.Should().Be(image.Coordinates.RA.ToString("R", CultureInfo.InvariantCulture));
            element.Attribute("Dec")!.Value.Should().Be(image.Coordinates.Dec.ToString("R", CultureInfo.InvariantCulture));
            element.Attribute("FoVW")!.Value.Should().Be(image.FoVWidth.ToString("R", CultureInfo.InvariantCulture));
            element.Attribute("FoVH")!.Value.Should().Be(image.FoVHeight.ToString("R", CultureInfo.InvariantCulture));
            element.Attribute("Rotation")!.Value.Should().Be(image.Rotation.ToString(CultureInfo.InvariantCulture));
            element.Attribute("Source")!.Value.Should().Be("NASASkySurvey");
            fileName.Should().NotContain(":");
            fileName.Should().NotContain("?");
            File.Exists(imagePath).Should().BeTrue();
            File.Exists(CacheImage.GetImagePathForThumbnail(imagePath, CacheImage.BigThumbnailSize)).Should().BeTrue();
            File.Exists(CacheImage.GetImagePathForThumbnail(imagePath, CacheImage.MediumThumbnailSize)).Should().BeTrue();
            File.Exists(CacheImage.GetImagePathForThumbnail(imagePath, CacheImage.SmallThumbnailSize)).Should().BeTrue();
        }

        /// <summary>
        /// Verifies that saving the same sky-survey image twice returns the existing cache entry instead of writing duplicates.
        /// This protects cache stability when the same framing request is repeated.
        /// </summary>
        [Test]
        public void SaveImageToCache_SameImageId_ReturnsExistingElement() {
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            SkySurveyImage image = CreateSkySurveyImage("Repeat Target", 1.25, 2.5, 0, 45, 45, "NASASkySurvey");

            XElement first = cache.SaveImageToCache(image);
            XElement second = cache.SaveImageToCache(image);

            second.Should().BeSameAs(first);
            cache.Cache.Elements("Image").Should().ContainSingle();
        }

        /// <summary>
        /// Verifies that cache lookup by source and coordinates restores the stored image metadata and bitmap.
        /// This protects offline framing workflows that reopen a cached survey image without contacting the remote provider.
        /// </summary>
        [Test]
        public async Task GetImage_BySourceAndCoordinates_ReturnsCachedImage() {
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            SkySurveyImage image = CreateSkySurveyImage("Cached Target", 8.25, -11.5, 37.25, 66, 44, "NASASkySurvey");
            cache.SaveImageToCache(image);

            SkySurveyImage restored = await cache.GetImage("NASASkySurvey", image.Coordinates.RA, image.Coordinates.Dec, image.Rotation, image.FoVWidth);

            restored.Should().NotBeNull();
            restored.Id.Should().Be(image.Id);
            restored.Name.Should().Be("Cached Target");
            restored.Coordinates.RA.Should().BeApproximately(image.Coordinates.RA, 1e-12);
            restored.Coordinates.Dec.Should().BeApproximately(image.Coordinates.Dec, 1e-12);
            restored.FoVWidth.Should().Be(image.FoVWidth);
            restored.FoVHeight.Should().Be(image.FoVHeight);
            restored.Rotation.Should().Be(image.Rotation);
            restored.Image.PixelWidth.Should().Be(image.Image.PixelWidth);
            restored.Image.PixelHeight.Should().Be(image.Image.PixelHeight);
            restored.Image.IsFrozen.Should().BeTrue();
        }

        /// <summary>
        /// Verifies that deleting a cache element removes the original image, thumbnails, and XML entry.
        /// This protects user cache-management behavior from leaving orphaned files behind.
        /// </summary>
        [Test]
        public void DeleteFromCache_RemovesFilesThumbnailsAndXmlEntry() {
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            SkySurveyImage image = CreateSkySurveyImage("Delete Target", 12.25, 22.5, 0, 30, 30, "NASASkySurvey");
            XElement element = cache.SaveImageToCache(image);
            string imagePath = Path.Combine(cachePath, element.Attribute("FileName")!.Value);
            string bigThumbnail = CacheImage.GetImagePathForThumbnail(imagePath, CacheImage.BigThumbnailSize);
            string mediumThumbnail = CacheImage.GetImagePathForThumbnail(imagePath, CacheImage.MediumThumbnailSize);
            string smallThumbnail = CacheImage.GetImagePathForThumbnail(imagePath, CacheImage.SmallThumbnailSize);

            cache.DeleteFromCache(element);

            File.Exists(imagePath).Should().BeFalse();
            File.Exists(bigThumbnail).Should().BeFalse();
            File.Exists(mediumThumbnail).Should().BeFalse();
            File.Exists(smallThumbnail).Should().BeFalse();
            cache.Cache.Elements("Image").Should().BeEmpty();
        }

        /// <summary>
        /// Verifies that clearing the cache deletes files and recreates an empty CacheInfo.xml.
        /// This protects the reset path used when users explicitly clear framing-assistant cache data.
        /// </summary>
        [Test]
        public void Clear_RemovesCacheContentsAndReinitializesInfoFile() {
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            cache.SaveImageToCache(CreateSkySurveyImage("Clear Target", 4.5, 6.75, 0, 20, 20, "NASASkySurvey"));

            cache.Clear();

            Directory.GetFiles(cachePath).Should().ContainSingle(path => Path.GetFileName(path) == "CacheInfo.xml");
            cache.Cache.Name.LocalName.Should().Be("ImageCacheInfo");
            cache.Cache.Elements("Image").Should().BeEmpty();
        }

        /// <summary>
        /// Verifies that CacheImage selects the smallest cached thumbnail when the plate is much smaller than the viewport.
        /// This protects the performance-sensitive overlay path from loading full-resolution images unnecessarily.
        /// </summary>
        [Test]
        public void CacheImage_GetImageForScale_WhenPlateIsSmall_LoadsSmallThumbnail() {
            string imagePath = Path.Combine(cachePath, "cache-source.jpg");
            Directory.CreateDirectory(cachePath);
            using (System.Drawing.Bitmap bitmap = new System.Drawing.Bitmap(40, 40)) {
                bitmap.Save(imagePath);
            }
            string thumbnailPath = CacheImage.GetImagePathForThumbnail(imagePath, CacheImage.SmallThumbnailSize);

            using CacheImage cacheImage = new CacheImage(ra: 1, dec: -0.00001, fovW: 12, fovH: 12, rotation: 0, path: imagePath);
            using System.Drawing.Bitmap rendered = cacheImage.GetImageForScale(totalFieldOfViewDeg: 20, totalWidth: 400);

            rendered.Width.Should().Be(CacheImage.SmallThumbnailSize);
            rendered.Height.Should().Be(CacheImage.SmallThumbnailSize);
            File.Exists(thumbnailPath).Should().BeTrue();
            cacheImage.Coordinates.Dec.Should().Be(0);
        }

        [Test]
        public async Task SkyMapImageCache_WhenViewportMoves_EvictsDecodedImagesBeyondCapacity() {
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            cache.SaveImageToCache(CreateSkySurveyImage("First", 0, 0, 0, 60, 60, "NASASkySurvey"));
            cache.SaveImageToCache(CreateSkySurveyImage("Second", 12, 0, 0, 60, 60, "NASASkySurvey"));
            SkyMapImageCache sut = new SkyMapImageCache(cache, decodedImageCapacity: 1);
            ViewportFoV firstViewport = new ViewportFoV(
                new Coordinates(0, 0, Epoch.J2000, Coordinates.RAType.Degrees),
                5,
                400,
                400,
                0);
            ViewportFoV secondViewport = new ViewportFoV(
                new Coordinates(180, 0, Epoch.J2000, Coordinates.RAType.Degrees),
                5,
                400,
                400,
                0);

            await sut.LoadAsync(firstViewport, CancellationToken.None);
            await sut.LoadAsync(secondViewport, CancellationToken.None);

            sut.DecodedImageCount.Should().BeLessThanOrEqualTo(sut.DecodedImageCapacity);
            sut.GetPlacements(new SkyMapViewportProjection(firstViewport)).Should().BeEmpty();
            sut.GetPlacements(new SkyMapViewportProjection(secondViewport)).Should().ContainSingle();
        }

        [Test]
        public async Task SkyMapImageCache_WhenByteBudgetIsExceeded_EvictsLeastRecentlyUsedImage() {
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            cache.SaveImageToCache(CreateSkySurveyImage("First", 0, 0, 0, 60, 60, "NASASkySurvey"));
            cache.SaveImageToCache(CreateSkySurveyImage("Second", 12, 0, 0, 60, 60, "NASASkySurvey"));
            ViewportFoV firstViewport = new ViewportFoV(
                new Coordinates(0, 0, Epoch.J2000, Coordinates.RAType.Degrees),
                5,
                400,
                400,
                0);
            ViewportFoV secondViewport = new ViewportFoV(
                new Coordinates(180, 0, Epoch.J2000, Coordinates.RAType.Degrees),
                5,
                400,
                400,
                0);
            SkyMapImageCache probe = new SkyMapImageCache(cache, maximumEstimatedBytes: long.MaxValue);
            await probe.LoadAsync(firstViewport, CancellationToken.None);
            long oneImageBudget = probe.EstimatedBytes;
            SkyMapImageCache sut = new SkyMapImageCache(cache, maximumEstimatedBytes: oneImageBudget);

            await sut.LoadAsync(firstViewport, CancellationToken.None);
            await sut.LoadAsync(secondViewport, CancellationToken.None);

            sut.EstimatedBytes.Should().BeLessThanOrEqualTo(sut.MaximumEstimatedBytes);
            sut.DecodedImageCount.Should().Be(1);
            sut.GetPlacements(new SkyMapViewportProjection(firstViewport)).Should().BeEmpty();
            sut.GetPlacements(new SkyMapViewportProjection(secondViewport)).Should().ContainSingle();
        }

        [Test]
        public async Task SkyMapImageCache_WhenViewportExceedsCapacity_KeepsEveryVisibleImage() {
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            cache.SaveImageToCache(CreateSkySurveyImage("Left", 23.9, 0, 0, 60, 60, "NASASkySurvey"));
            cache.SaveImageToCache(CreateSkySurveyImage("Center", 0, 0, 0, 60, 60, "NASASkySurvey"));
            cache.SaveImageToCache(CreateSkySurveyImage("Right", 0.1, 0, 0, 60, 60, "NASASkySurvey"));
            SkyMapImageCache sut = new SkyMapImageCache(cache, decodedImageCapacity: 1, maximumEstimatedBytes: 1);
            ViewportFoV viewport = new ViewportFoV(
                new Coordinates(0, 0, Epoch.J2000, Coordinates.RAType.Degrees),
                5,
                400,
                400,
                0);

            await sut.LoadAsync(viewport, CancellationToken.None);

            sut.GetPlacements(new SkyMapViewportProjection(viewport)).Should().HaveCount(3);
        }

        [Test]
        public async Task SkyMapImageCache_WhenPanningRepeatedly_KeepsActiveTilesWithoutAccumulatingHistory() {
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            cache.SaveImageToCache(CreateSkySurveyImage("First Left", 23.9, 0, 0, 60, 60, "NASASkySurvey"));
            cache.SaveImageToCache(CreateSkySurveyImage("First Center", 0, 0, 0, 60, 60, "NASASkySurvey"));
            cache.SaveImageToCache(CreateSkySurveyImage("First Right", 0.1, 0, 0, 60, 60, "NASASkySurvey"));
            cache.SaveImageToCache(CreateSkySurveyImage("Second Left", 11.9, 0, 0, 60, 60, "NASASkySurvey"));
            cache.SaveImageToCache(CreateSkySurveyImage("Second Center", 12, 0, 0, 60, 60, "NASASkySurvey"));
            cache.SaveImageToCache(CreateSkySurveyImage("Second Right", 12.1, 0, 0, 60, 60, "NASASkySurvey"));
            SkyMapImageCache sut = new SkyMapImageCache(cache, decodedImageCapacity: 1, maximumEstimatedBytes: 1);
            ViewportFoV firstViewport = new ViewportFoV(
                new Coordinates(0, 0, Epoch.J2000, Coordinates.RAType.Degrees),
                5,
                400,
                400,
                0);
            ViewportFoV secondViewport = new ViewportFoV(
                new Coordinates(180, 0, Epoch.J2000, Coordinates.RAType.Degrees),
                5,
                400,
                400,
                0);

            for (int i = 0; i < 25; i++) {
                ViewportFoV viewport = i % 2 == 0 ? firstViewport : secondViewport;
                await sut.LoadAsync(viewport, CancellationToken.None);

                sut.GetPlacements(new SkyMapViewportProjection(viewport)).Should().HaveCount(3);
                sut.DecodedImageCount.Should().Be(3);
            }
        }

        [Test]
        public async Task SkyMapImageCache_AltAzProjection_PositionsTileAgainstHorizontalGrid() {
            DateTime at = new DateTime(2026, 7, 27, 22, 0, 0, DateTimeKind.Utc);
            SkyMapObserverSnapshot observer = new SkyMapObserverSnapshot(50, 10, at);
            Coordinates center = observer.ToCelestial(new SkyMapHorizontalCoordinates(35, 180));
            Coordinates tileCoordinates = observer.ToCelestial(new SkyMapHorizontalCoordinates(35, 182));
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            cache.SaveImageToCache(CreateSkySurveyImage(
                "Horizontal tile",
                tileCoordinates.RA,
                tileCoordinates.Dec,
                0,
                60,
                60,
                "NASASkySurvey"));
            ViewportFoV viewport = new ViewportFoV(center, 20, 400, 400, 0);
            SkyMapViewportProjection projection = new SkyMapViewportProjection(viewport, SkyMapProjectionMode.AltAz, observer);
            SkyMapImageCache sut = new SkyMapImageCache(cache);

            await sut.LoadAsync(viewport, CancellationToken.None);
            SkyMapImagePlacement placement = sut.GetPlacements(projection).Single();

            placement.Center.Should().Be(projection.Project(tileCoordinates));
            placement.Center.Y.Should().BeApproximately(viewport.ViewPortCenterPoint.Y, 1);
        }

        [Test]
        public async Task SkyMapImageCache_EquatorialProjection_PreservesImageOrientation() {
            Coordinates tileCoordinates = new Coordinates(5, 20, Epoch.J2000, Coordinates.RAType.Hours);
            const double imageRotation = 17;
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            cache.SaveImageToCache(CreateSkySurveyImage(
                "Oriented equatorial tile",
                tileCoordinates.RA,
                tileCoordinates.Dec,
                imageRotation,
                60,
                60,
                "NASASkySurvey"));
            ViewportFoV viewport = new ViewportFoV(tileCoordinates, 20, 400, 400, 13);
            SkyMapViewportProjection projection = new SkyMapViewportProjection(viewport);
            SkyMapImageCache sut = new SkyMapImageCache(cache);

            await sut.LoadAsync(viewport, CancellationToken.None);
            SkyMapImagePlacement placement = sut.GetPlacements(projection).Single();
            System.Windows.Point top = projection.Project(OffsetCoordinates(tileCoordinates, -imageRotation));
            double expectedRotation = AstroUtil.EuclidianModulus(AstroUtil.ToDegree(Math.Atan2(
                top.Y - placement.Center.Y,
                top.X - placement.Center.X)) + 90, 360);

            placement.FlipHorizontally.Should().BeFalse();
            AstroUtil.EuclidianModulus(placement.Rotation, 360).Should().BeApproximately(expectedRotation, 0.05);
        }

        [TestCase(45.153436349090754, 0)]
        [TestCase(45.153436349090754, 180)]
        [TestCase(-45.153436349090754, 0)]
        [TestCase(-45.153436349090754, 180)]
        public async Task SkyMapImageCache_WhenZoomChanges_PreservesIssue71TileOrientation(
            double declination,
            double viewportRotation) {
            Coordinates tileCoordinates = new Coordinates(
                21.073240111482587,
                declination,
                Epoch.J2000,
                Coordinates.RAType.Hours);
            const double imageRotation = 179.44002835323062;
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            cache.SaveImageToCache(CreateSkySurveyImage(
                "Issue 71 tile",
                tileCoordinates.RA,
                tileCoordinates.Dec,
                imageRotation,
                210.89612594552327,
                210.89612594552327,
                nameof(FileSkySurvey)));
            SkyMapImageCache sut = new SkyMapImageCache(cache);

            (double FieldOfView, int ExpectedPixelWidth)[] zoomSequence = [
                (40, 75),
                (20, 150),
                (6, 500),
                (4, 4),
                (6, 500),
                (20, 150),
                (40, 75)
            ];
            foreach ((double fieldOfView, int expectedPixelWidth) in zoomSequence) {
                ViewportFoV viewport = new ViewportFoV(tileCoordinates, fieldOfView, 1644, 1513, viewportRotation);
                SkyMapViewportProjection projection = new SkyMapViewportProjection(viewport);

                await sut.LoadAsync(viewport, CancellationToken.None);
                SkyMapImagePlacement placement = sut.GetPlacements(projection).Single();
                System.Windows.Point top = projection.Project(OffsetCoordinates(tileCoordinates, -imageRotation));
                double expectedRotation = AstroUtil.EuclidianModulus(AstroUtil.ToDegree(Math.Atan2(
                    top.Y - placement.Center.Y,
                    top.X - placement.Center.X)) + 90, 360);

                placement.FlipHorizontally.Should().BeFalse();
                placement.Image.PixelWidth.Should().Be(expectedPixelWidth);
                AstroUtil.EuclidianModulus(placement.Rotation, 360).Should().BeApproximately(expectedRotation, 0.05);
            }
        }

        [Test]
        public void CacheSkySurveyImageFactory_WhenFieldOfViewChanges_PreservesCenteredTileOrientation() {
            Coordinates tileCoordinates = new Coordinates(
                21.073240111482587,
                45.153436349090754,
                Epoch.J2000,
                Coordinates.RAType.Hours);
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            cache.SaveImageToCache(new SkySurveyImage {
                Name = "Issue 71 directional tile",
                Source = nameof(FileSkySurvey),
                Coordinates = tileCoordinates,
                Rotation = 179.44002835323062,
                FoVWidth = 210.89612594552327,
                FoVHeight = 210.89612594552327,
                Image = CreateDirectionalBitmapSource()
            });
            CacheSkySurveyImageFactory sut = new CacheSkySurveyImageFactory(400, 190, cache);

            System.Windows.Point tenDegreeMarker = FindRedMarkerCentroid(sut.Render(tileCoordinates, 10, 0));
            System.Windows.Point twelveDegreeMarker = FindRedMarkerCentroid(sut.Render(tileCoordinates, 12, 0));

            tenDegreeMarker.X.Should().BeGreaterThan(200);
            tenDegreeMarker.Y.Should().BeGreaterThan(95);
            twelveDegreeMarker.X.Should().BeGreaterThan(200);
            twelveDegreeMarker.Y.Should().BeGreaterThan(95);
        }

        [Test]
        [NonParallelizable]
        public void CacheSkySurveyImageFactory_ManyRows_ReleasesLoadedFramesAfterEachRow() {
            const int size = 2000;
            Coordinates center = new Coordinates(5, 20, Epoch.J2000, Coordinates.RAType.Hours);
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            cache.SaveImageToCache(new SkySurveyImage {
                Name = "Wide frame",
                Source = "NASASkySurvey",
                Coordinates = center,
                FoVWidth = 60,
                FoVHeight = 60,
                Image = CreateGradientBitmapSource(size, size)
            });

            // The first row also loads codecs and fonts
            BitmapSource firstRow = new CacheSkySurveyImageFactory(400, 190, cache).Render(center, 0.15, 0);
            byte[] firstPixels = GetPixels(firstRow);
            long before = GetPrivateBytes();

            // Each row needs the full frame, about 16 MB of native memory
            for (int i = 0; i < 12; i++) {
                new CacheSkySurveyImageFactory(400, 190, cache).Render(center, 0.15, 0);
            }

            (GetPrivateBytes() - before).Should().BeLessThan(80L * 1024 * 1024);
            firstPixels.Should().Contain(x => x != 0);
            GetPixels(firstRow).Should().Equal(firstPixels, "a row that is still shown must not depend on released frames");
        }

        [Test]
        public void SaveImageToCache_WritesTheSameFilesAsDirectEncoding(
            [Values("file", "download", "mosaic", "flipped")] string kind,
            [Values] bool encodeOnWorker) {
            BitmapSource image = CreateSurveyBitmapSource(kind);
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            EncodedSkySurveyImage? encodedImage = encodeOnWorker ? Task.Run(() => EncodedSkySurveyImage.Create(image)).GetAwaiter().GetResult() : null;

            XElement element = cache.SaveImageToCache(new SkySurveyImage {
                Name = "Direct",
                Source = "NASASkySurvey",
                Coordinates = new Coordinates(1, 2, Epoch.J2000, Coordinates.RAType.Hours),
                FoVWidth = 60,
                FoVHeight = 40,
                Image = image
            }, encodedImage);

            string path = Path.Combine(cachePath, element.Attribute("FileName")!.Value);
            File.ReadAllBytes(path).Should().Equal(EncodeDirectly(image));
            foreach (int size in new[] { CacheImage.SmallThumbnailSize, CacheImage.MediumThumbnailSize, CacheImage.BigThumbnailSize }) {
                TransformedBitmap thumbnail = new TransformedBitmap(image, new ScaleTransform((double)size / image.PixelWidth, (double)size / image.PixelHeight));
                File.ReadAllBytes(CacheImage.GetImagePathForThumbnail(path, size)).Should().Equal(EncodeDirectly(thumbnail));
            }
        }

        [TestCase(System.Windows.Interop.RenderMode.Default, false)]
        [TestCase(System.Windows.Interop.RenderMode.SoftwareOnly, true)]
        [NonParallelizable]
        public async Task SkyMapImageCache_KeepsGdiCopiesOnlyForSoftwareComposition(System.Windows.Interop.RenderMode renderMode, bool expectCopy) {
            System.Windows.Interop.RenderMode previousMode = RenderOptions.ProcessRenderMode;
            try {
                RenderOptions.ProcessRenderMode = renderMode;
                CacheSkySurvey cache = new CacheSkySurvey(cachePath);
                cache.SaveImageToCache(CreateSkySurveyImage("Tile", 0, 0, 0, 60, 60, "NASASkySurvey"));
                ViewportFoV viewport = new ViewportFoV(new Coordinates(0, 0, Epoch.J2000, Coordinates.RAType.Hours), 1, 800, 600, 0);
                using SkyMapImageCache sut = new SkyMapImageCache(cache);

                await sut.LoadAsync(viewport, CancellationToken.None);
                SkyMapImagePlacement placement = sut.GetPlacements(new SkyMapViewportProjection(viewport)).Single();

                placement.Image.Should().NotBeNull();
                (placement.RasterImage != null).Should().Be(expectCopy);
            } finally {
                RenderOptions.ProcessRenderMode = previousMode;
            }
        }

        [TestCase(50, 45, 180, 38, 205, 11)]
        [TestCase(50, 45, 180, 38, 155, 11)]
        [TestCase(50, 70, 350, 60, 10, 0)]
        [TestCase(-33, 45, 0, 30, 25, 27)]
        [TestCase(-33, 45, 0, 30, 335, 27)]
        public async Task SkyMapImageCache_AltAzProjection_AlignsBothImageAxesWithCelestialOrientation(
            double latitude,
            double centerAltitude,
            double centerAzimuth,
            double tileAltitude,
            double tileAzimuth,
            double viewportRotation) {
            DateTime at = new DateTime(2026, 7, 27, 22, 0, 0, DateTimeKind.Utc);
            SkyMapObserverSnapshot observer = new SkyMapObserverSnapshot(latitude, 10, at);
            Coordinates center = observer.ToCelestial(new SkyMapHorizontalCoordinates(centerAltitude, centerAzimuth));
            Coordinates tileCoordinates = observer.ToCelestial(new SkyMapHorizontalCoordinates(tileAltitude, tileAzimuth));
            const double imageRotation = 17;
            CacheSkySurvey cache = new CacheSkySurvey(cachePath);
            cache.SaveImageToCache(CreateSkySurveyImage(
                "Oriented horizontal tile",
                tileCoordinates.RA,
                tileCoordinates.Dec,
                imageRotation,
                60,
                60,
                "NASASkySurvey"));
            ViewportFoV viewport = new ViewportFoV(center, 40, 800, 600, viewportRotation);
            SkyMapViewportProjection projection = new SkyMapViewportProjection(viewport, SkyMapProjectionMode.AltAz, observer);
            SkyMapImageCache sut = new SkyMapImageCache(cache);

            await sut.LoadAsync(viewport, CancellationToken.None);
            SkyMapImagePlacement placement = sut.GetPlacements(projection).Single();
            System.Windows.Point top = projection.Project(OffsetCoordinates(tileCoordinates, -imageRotation));
            System.Windows.Point right = projection.Project(OffsetCoordinates(tileCoordinates, 270 - imageRotation));
            double expectedTopRotation = AstroUtil.EuclidianModulus(AstroUtil.ToDegree(Math.Atan2(
                top.Y - placement.Center.Y,
                top.X - placement.Center.X)) + 90, 360);
            double expectedRightAngle = AstroUtil.EuclidianModulus(AstroUtil.ToDegree(Math.Atan2(
                right.Y - placement.Center.Y,
                right.X - placement.Center.X)), 360);
            double actualRightAngle = AstroUtil.EuclidianModulus(
                placement.Rotation + (placement.FlipHorizontally ? 180 : 0),
                360);

            AstroUtil.EuclidianModulus(placement.Rotation, 360).Should().BeApproximately(expectedTopRotation, 0.05);
            actualRightAngle.Should().BeApproximately(expectedRightAngle, 0.05);
        }

        private static Coordinates OffsetCoordinates(Coordinates coordinates, double positionAngle) {
            const double referenceDistance = 0.01;
            double longitude = AstroUtil.ToRadians(coordinates.RADegrees);
            double latitude = AstroUtil.ToRadians(coordinates.Dec);
            double bearing = AstroUtil.ToRadians(positionAngle);
            double distance = AstroUtil.ToRadians(referenceDistance);
            double referenceLatitude = Math.Asin(
                Math.Sin(latitude) * Math.Cos(distance)
                + Math.Cos(latitude) * Math.Sin(distance) * Math.Cos(bearing));
            double referenceLongitude = longitude + Math.Atan2(
                Math.Sin(bearing) * Math.Sin(distance) * Math.Cos(latitude),
                Math.Cos(distance) - Math.Sin(latitude) * Math.Sin(referenceLatitude));
            return new Coordinates(
                AstroUtil.EuclidianModulus(AstroUtil.ToDegree(referenceLongitude), 360),
                AstroUtil.ToDegree(referenceLatitude),
                Epoch.J2000,
                Coordinates.RAType.Degrees);
        }

        private static SkySurveyImage CreateSkySurveyImage(string name, double raHours, double decDegrees, double rotation, double fovWidth, double fovHeight, string source) {
            return new SkySurveyImage {
                Name = name,
                Source = source,
                Coordinates = new Coordinates(raHours, decDegrees, Epoch.J2000, Coordinates.RAType.Hours),
                Rotation = rotation,
                FoVWidth = fovWidth,
                FoVHeight = fovHeight,
                Image = CreateBitmapSource()
            };
        }

        private static BitmapSource CreateBitmapSource() {
            const int width = 4;
            const int height = 4;
            byte[] pixels = new byte[width * height * 4];
            for (int i = 0; i < pixels.Length; i += 4) {
                pixels[i] = 32;
                pixels[i + 1] = 96;
                pixels[i + 2] = 192;
                pixels[i + 3] = 255;
            }

            BitmapSource source = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            source.Freeze();
            return source;
        }

        private static BitmapSource CreateGradientBitmapSource(int width, int height) {
            byte[] pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    int offset = (y * width + x) * 4;
                    pixels[offset] = (byte)(x + y);
                    pixels[offset + 1] = (byte)(x / 8);
                    pixels[offset + 2] = (byte)(y / 8);
                    pixels[offset + 3] = 255;
                }
            }

            BitmapSource source = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            source.Freeze();
            return source;
        }

        private static byte[] GetPixels(BitmapSource source) {
            int stride = source.PixelWidth * 4;
            byte[] pixels = new byte[stride * source.PixelHeight];
            source.CopyPixels(pixels, stride, 0);
            return pixels;
        }

        /// <summary>
        /// The bitmap types that the framing assistant gets from its image sources
        /// </summary>
        private static BitmapSource CreateSurveyBitmapSource(string kind) {
            BitmapSource pixels = CreateGradientBitmapSource(613, 407);
            BitmapSource source;
            switch (kind) {
                case "download":
                    using (MemoryStream stream = new MemoryStream()) {
                        PngBitmapEncoder encoder = new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(pixels));
                        encoder.Save(stream);
                        stream.Position = 0;
                        BitmapImage download = new BitmapImage();
                        download.BeginInit();
                        download.StreamSource = stream;
                        download.CacheOption = BitmapCacheOption.OnLoad;
                        download.EndInit();
                        source = download;
                    }
                    break;

                case "mosaic":
                    DrawingVisual visual = new DrawingVisual();
                    using (DrawingContext drawingContext = visual.RenderOpen()) {
                        drawingContext.DrawImage(pixels, new System.Windows.Rect(0, 0, 613, 407));
                    }
                    RenderTargetBitmap target = new RenderTargetBitmap(613, 407, 96, 96, PixelFormats.Pbgra32);
                    target.Render(visual);
                    source = target;
                    break;

                case "flipped":
                    source = new TransformedBitmap(pixels, new ScaleTransform(-1, 1));
                    break;

                default:
                    source = pixels;
                    break;
            }

            source.Freeze();
            return source;
        }

        private byte[] EncodeDirectly(BitmapSource image) {
            string path = Path.Combine(cachePath, $"{Guid.NewGuid():N}.jpg");
            using (FileStream stream = new FileStream(path, FileMode.Create)) {
                JpegBitmapEncoder encoder = new JpegBitmapEncoder { QualityLevel = 70 };
                encoder.Frames.Add(BitmapFrame.Create(image));
                encoder.Save(stream);
            }
            return File.ReadAllBytes(path);
        }

        private static long GetPrivateBytes() {
            using Process process = Process.GetCurrentProcess();
            return process.PrivateMemorySize64;
        }

        private static BitmapSource CreateDirectionalBitmapSource() {
            const int width = 32;
            const int height = 32;
            byte[] pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    int offset = (y * width + x) * 4;
                    bool marker = x < 8 && y < 8;
                    pixels[offset] = marker ? (byte)0 : (byte)255;
                    pixels[offset + 1] = 0;
                    pixels[offset + 2] = marker ? (byte)255 : (byte)0;
                    pixels[offset + 3] = 255;
                }
            }

            BitmapSource source = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            source.Freeze();
            return source;
        }

        private static System.Windows.Point FindRedMarkerCentroid(BitmapSource source) {
            int stride = source.PixelWidth * 4;
            byte[] pixels = new byte[stride * source.PixelHeight];
            source.CopyPixels(pixels, stride, 0);
            double totalX = 0;
            double totalY = 0;
            int count = 0;
            for (int y = 0; y < source.PixelHeight; y++) {
                for (int x = 0; x < source.PixelWidth; x++) {
                    int offset = y * stride + x * 4;
                    if (pixels[offset + 2] > 160 && pixels[offset] < 100 && pixels[offset + 1] < 100) {
                        totalX += x;
                        totalY += y;
                        count++;
                    }
                }
            }

            count.Should().BeGreaterThan(0);
            return new System.Windows.Point(totalX / count, totalY / count);
        }

        private static XElement CreateLegacyCacheImageElement(string fileName, string rotation) {
            return new XElement("Image",
                new XAttribute("RA", "1"),
                new XAttribute("Dec", "2"),
                new XAttribute("Rotation", rotation),
                new XAttribute("FoVW", "30"),
                new XAttribute("FoVH", "20"),
                new XAttribute("FileName", fileName),
                new XAttribute("Name", Path.GetFileNameWithoutExtension(fileName)));
        }
    }
}
