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
using Moq;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.WPF.Base.Model.Equipment.MyCamera.Simulator;
using System.Reflection;

namespace NINA.Test.Equipment.Camera {

    [TestFixture]
    public class SimulatorCameraTest {

        [TestCase(1, 1, 3, 2, 3, 2)]
        [TestCase(0, 0, 8, 2, 8, 2)]
        [TestCase(0, 0, 9, 2, 8, 6)]
        [TestCase(0, 0, 8, 7, 8, 6)]
        [TestCase(6, 0, 3, 6, 8, 6)]
        [TestCase(0, 5, 8, 2, 8, 6)]
        public async Task LoadImage_WithSubSample_CropsOnlyWhenTheAreaFits(int x, int y, int width, int height, int expectedWidth, int expectedHeight) {
            var utility = new ImageDataFactoryTestUtility();
            var loaded = utility.ImageDataFactory.CreateBaseImageData(new ushort[8 * 6], 8, 6, 16, false, new ImageMetaData());
            var imageDataFactory = new Mock<IImageDataFactory>();
            imageDataFactory.Setup(f => f.CreateFromFile(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(loaded);
            imageDataFactory.Setup(f => f.CreateBaseImageData(It.IsAny<ushort[]>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<ImageMetaData>()))
                .Returns((ushort[] input, int w, int h, int bitDepth, bool isBayered, ImageMetaData metaData) =>
                    utility.ImageDataFactory.CreateBaseImageData(input, w, h, bitDepth, isBayered, metaData));
            var profileService = new Mock<IProfileService>();
            profileService.SetupGet(f => f.ActiveProfile.CameraSettings.BitDepth).Returns(16);
            profileService.SetupGet(f => f.ActiveProfile.PluginSettings).Returns(new PluginSettings());
            var sut = new SimulatorCamera(profileService.Object, Mock.Of<ITelescopeMediator>(), Mock.Of<IExposureDataFactory>(), imageDataFactory.Object) {
                EnableSubSample = true,
                SubSampleX = x,
                SubSampleY = y,
                SubSampleWidth = width,
                SubSampleHeight = height
            };
            sut.UpdateSubSampleArea();
            var path = Path.GetTempFileName();

            try {
                await (Task)typeof(SimulatorCamera).GetMethod("LoadImage", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(sut, new object[] { path })!;
            } finally {
                File.Delete(path);
            }

            sut.CameraXSize.Should().Be(expectedWidth);
            sut.CameraYSize.Should().Be(expectedHeight);
        }
    }
}
