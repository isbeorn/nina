#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using ASCOM;
using ASCOM.Com.DriverAccess;
using ASCOM.Common.DeviceInterfaces;
using FluentAssertions;
using Moq;
using NINA.Equipment.Utility;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace NINA.Test.Equipment.Camera {

    [TestFixture]
    public class ComImageReaderTest {

        [TestCase(1, 1)]
        [TestCase(3, 5)]
        [TestCase(17, 9)]
        [TestCase(67, 33)]
        public async Task Read_Int32Image_EqualsTheImageOfTheAscomLibrary(int width, int height) {
            int[,] image = CreateImage(width, height, value => value);
            ushort[] expected = await GetPixelsOfTheAscomLibrary(image);

            object result = Read(new ComTestDriver(_ => image));

            var rows = result.Should().BeOfType<RowOrderedImage>().Subject;
            rows.Width.Should().Be(width);
            rows.Height.Should().Be(height);
            rows.Pixels.Should().Equal(expected);
        }

        [Test]
        public void Read_OtherElementType_ReturnsTheArrayOfTheRuntimeAfterOneRead() {
            short[,] image = CreateImage(5, 3, value => (short)value);
            var driver = new ComTestDriver(_ => image);

            object result = Read(driver);

            result.Should().BeOfType<short[,]>();
            ((short[,])result).Cast<short>().Should().Equal(image.Cast<short>());
            driver.Reads.Should().Be(1);
        }

        [Test]
        public void Read_ColorImage_ReturnsTheArrayOfTheRuntime() {
            object result = Read(new ComTestDriver(_ => new int[4, 3, 3]));

            result.Should().BeOfType<int[,,]>();
        }

        /// <summary>
        /// Verifies an array with smaller elements than the driver says is not read past its end, which would end the process
        /// </summary>
        [Test]
        public void Convert_ArrayWithSmallerElementsThanItsVariantSays_Throws() {
            nint safeArray = SafeArrayCreate((ushort)VarEnum.VT_I2, 2, [new Bound(4), new Bound(3)]);
            ComVariant variant = ComVariant.CreateRaw(VarEnum.VT_ARRAY | VarEnum.VT_I4, safeArray);
            try {
                Action convert = () => ComImageReader.Convert(ref variant);

                convert.Should().Throw<SafeArrayTypeMismatchException>();
            } finally {
                Marshal.ThrowExceptionForHR(SafeArrayDestroy(safeArray));
            }
        }

        [Test]
        public void TryRead_DriverReturnsNothing_DoesNotAskAgain() {
            bool isRead = ComImageReader.TryRead(CreateCamera(new ComTestDriver(_ => null)), out object image);

            isRead.Should().BeTrue();
            image.Should().BeNull();
        }

        [Test]
        public void TryRead_DriverFails_ThrowsTheErrorOfTheDriver() {
            var error = new COMException("Readout failed: USB timeout", unchecked((int)0x80040500)) { Source = "Test.Driver" };
            var driver = new ComTestDriver(_ => throw error);

            Action act = () => Read(driver);

            var driverError = act.Should().Throw<TargetInvocationException>().Which.InnerException.Should().BeOfType<DriverException>().Subject;
            driverError.HResult.Should().Be(error.HResult);
            driverError.Message.Should().Be(error.Message);
            driverError.Source.Should().Be(error.Source);
            driver.Reads.Should().Be(1);
        }

        [Test]
        public void TryRead_DriverHasNoImage_LeavesTheErrorToTheAscomLibrary() {
            ComImageReader.TryRead(CreateCamera(new ComTestDriverWithoutImage()), out _).Should().BeFalse();
        }

        [Test]
        public void TryRead_CameraIsNotAComDriver_LeavesTheImageToTheAscomLibrary() {
            ComImageReader.TryRead(Mock.Of<ICameraV4>(), out _).Should().BeFalse();
        }

        private static object Read(object driver) {
            ComImageReader.TryRead(CreateCamera(driver), out object image).Should().BeTrue();

            return image;
        }

        private static T[,] CreateImage<T>(int width, int height, Func<int, T> convert) {
            int[] corners = [0, 1, short.MaxValue, 32768, 65535, 65536, 70000, -1, -32768, int.MinValue, int.MaxValue];
            var random = new Random(1);
            var image = new T[width, height];
            for (int x = 0; x < width; x++) {
                for (int y = 0; y < height; y++) {
                    int index = x * height + y;
                    image[x, y] = convert(index < corners.Length ? corners[index] : random.Next(int.MinValue, int.MaxValue));
                }
            }

            return image;
        }

        private static async Task<ushort[]> GetPixelsOfTheAscomLibrary(int[,] image) {
            ushort[] pixels = [];
            var factory = new Mock<IImageDataFactory>();
            factory.Setup(x => x.CreateBaseImageData(It.IsAny<IImageArray>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<ImageMetaData>()))
                .Callback<IImageArray, int, int, int, bool, ImageMetaData>((array, _, _, _, _, _) => pixels = array.FlatArray);
            await new Flipped2DExposureData(image, 16, false, new ImageMetaData(), factory.Object).ToImageData();

            return pixels;
        }

        /// <summary>
        /// The constructor of the ASCOM library needs a registered driver, so place the driver where the library keeps it
        /// </summary>
        internal static ICameraV4 CreateCamera(object driver) {
            var access = RuntimeHelpers.GetUninitializedObject(typeof(DynamicAccess));
            SetDevice(typeof(DynamicAccess), access, driver);
            var camera = RuntimeHelpers.GetUninitializedObject(typeof(ASCOM.Com.DriverAccess.Camera));
            SetDevice(typeof(ASCOMDevice), camera, access);

            return (ICameraV4)camera;
        }

        private static void SetDevice(Type type, object instance, object device) {
            FieldInfo? field = type.GetField("device", BindingFlags.Instance | BindingFlags.NonPublic);
            field.Should().NotBeNull("ComImageReader depends on how the ASCOM library keeps the driver");
            field!.SetValue(instance, device);
        }

        [StructLayout(LayoutKind.Sequential)]
        private readonly struct Bound(uint count) {
            private readonly uint count = count;
            private readonly int first = 0;
        }

        [DllImport("oleaut32.dll")]
        private static extern nint SafeArrayCreate(ushort elementType, uint dimensions, Bound[] bounds);

        [DllImport("oleaut32.dll")]
        private static extern int SafeArrayDestroy(nint safeArray);
    }

    /// <summary>
    /// The members that <see cref="NINA.Equipment.Equipment.MyCamera.AscomCamera"/> needs for a download. The runtime does not hand
    /// out a mock as a COM object
    /// </summary>
    [ComVisible(true)]
    public class ComTestDriver(Func<int, object?> readImage) {

        [ComVisible(false)]
        public int Reads { get; private set; }

        public object? ImageArray => readImage(++Reads);
        public bool ImageReady => true;
        public bool Connected { get; set; }
        public short InterfaceVersion => 3;
        public string Name => "Test ASCOM Camera";
        public SensorType SensorType { get; set; }
        public int MaxADU => 65535;
        public short MaxBinX => 1;
        public short MaxBinY => 1;
        public bool CanAsymmetricBin => false;
        public bool CanFastReadout => false;
        public bool CanSetCCDTemperature => false;
        public short BinX => 1;
        public short BinY => 1;
        public short BayerOffsetX => 0;
        public short BayerOffsetY => 0;
        public short Gain => 0;
        public int Offset => 0;
        public int OffsetMin => 0;
        public double CCDTemperature => 0;
        public double SetCCDTemperature => 0;
        public double ElectronsPerADU => 0;
        public double PixelSizeX => 0;
        public ArrayList ReadoutModes => ["Default"];
    }

    [ComVisible(true)]
    public class ComTestDriverWithoutImage {
    }
}
