#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Utility;
using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using NINA.Core.Model;
using NINA.Core.Locale;
using NINA.Image.Interfaces;
using System.Windows.Media.Imaging;
using NINA.Core.Enum;
using NINA.Image.RawConverter;
using NINA.Image.ImageAnalysis;
using NINA.Profile.Interfaces;
using NINA.Core.Interfaces;

namespace NINA.Image.ImageData {

    public abstract class BaseExposureData : IExposureData {
        protected readonly IImageDataFactory imageDataFactory;

        public int BitDepth { get; private set; }
        public ImageMetaData MetaData { get; private set; }

        protected BaseExposureData(int bitDepth, ImageMetaData metadata, IImageDataFactory imageDataFactory) {
            this.BitDepth = bitDepth;
            this.MetaData = metadata;
            this.imageDataFactory = imageDataFactory;
        }

        public abstract Task<IImageData> ToImageData(IProgress<ApplicationStatus> progress = default, CancellationToken cancelToken = default);
    }

    public class CachedExposureData : BaseExposureData {
        private readonly IImageData imageData;

        public CachedExposureData(IImageData imageData, IImageDataFactory imageDataFactory)
            : base(imageData.Properties.BitDepth, imageData.MetaData, imageDataFactory) {
            this.imageData = imageData;
        }

        public override Task<IImageData> ToImageData(IProgress<ApplicationStatus> progress = default, CancellationToken cancelToken = default) {
            return Task.FromResult(this.imageData);
        }
    }

    public class Flipped2DExposureData : BaseExposureData {
        private readonly Array flatArray;
        public bool IsBayered { get; private set; }
        public bool Create32BitData { get; }
        public int Width { get; }
        public int Height { get; }

        public Flipped2DExposureData(
            Array flipped2DArray,
            int bitDepth,
            bool isBayered,
            ImageMetaData metaData,
            IImageDataFactory imageDataFactory,
            bool create32BitData = false)
            : base(bitDepth, metaData, imageDataFactory) {
            if (flipped2DArray.Rank > 2) { throw new NotSupportedException(); }
            this.Width = flipped2DArray.GetLength(0);
            this.Height = flipped2DArray.GetLength(1);

            if (this.Create32BitData && flipped2DArray.GetType() == typeof(int[,])) {
                this.flatArray = FlipAndProcessAsInt((int[,])flipped2DArray, flipped2DArray.GetLength(0), flipped2DArray.GetLength(1), (int)(flipped2DArray.GetLength(0) * flipped2DArray.GetLength(1)));
            } else {
                this.flatArray = FlipAndConvert2d(flipped2DArray);
            }
            this.IsBayered = isBayered;
            Create32BitData = create32BitData;
        }

        /// <summary>
        /// Takes over an image that the camera has already stored row by row
        /// </summary>
        internal Flipped2DExposureData(
            ushort[] rows,
            int width,
            int height,
            int bitDepth,
            bool isBayered,
            ImageMetaData metaData,
            IImageDataFactory imageDataFactory,
            bool create32BitData)
            : base(bitDepth, metaData, imageDataFactory) {
            Width = width;
            Height = height;
            flatArray = rows;
            IsBayered = isBayered;
            Create32BitData = create32BitData;
        }

        public override async Task<IImageData> ToImageData(IProgress<ApplicationStatus> progress = default, CancellationToken cancelToken = default) {
            switch(flatArray) {
                case int[] integers:
                    return imageDataFactory.CreateBaseImageData(
                        imageArray: new ImageArrayInt(integers),
                        width: Width,
                        height: Height,
                        bitDepth: this.BitDepth,
                        isBayered: this.IsBayered,
                        metaData: this.MetaData);
                case ushort[] ushorts:
                    return imageDataFactory.CreateBaseImageData(
                        imageArray: new ImageArray(ushorts),
                        width: Width,
                        height: Height,
                        bitDepth: this.BitDepth,
                        isBayered: this.IsBayered,
                        metaData: this.MetaData);
                default:
                    throw new InvalidOperationException($"Unsupported array type: {flatArray.GetType()}");
            }
        }

        /// <summary>
        /// Turns a [x, y] array into a row major array, narrowing each value to its low 16 bits.
        /// Works in tiles because one of the two sides is always accessed with a stride of a full column or row.
        /// </summary>
        private static unsafe ushort[] Transpose<T>(T[,] arr) where T : unmanaged, INumberBase<T> {
            // Few source columns per tile avoid cache set conflicts for sensors with power of two dimensions
            const int tileWidth = 16;
            const int tileHeight = 64;

            int width = arr.GetLength(0);
            int height = arr.GetLength(1);
            ushort[] flatArray = GC.AllocateUninitializedArray<ushort>(width * height);

            fixed (T* source = arr)
            fixed (ushort* target = flatArray) {
                for (int tileY = 0; tileY < height; tileY += tileHeight) {
                    int endY = Math.Min(tileY + tileHeight, height);

                    for (int tileX = 0; tileX < width; tileX += tileWidth) {
                        int endX = Math.Min(tileX + tileWidth, width);

                        for (int y = tileY; y < endY; y++) {
                            T* column = source + (long)tileX * height + y;
                            ushort* row = target + (long)y * width;

                            for (int x = tileX; x < endX; x++, column += height) {
                                row[x] = ushort.CreateTruncating(*column);
                            }
                        }
                    }
                }
            }

            return flatArray;
        }

        private static ushort[] FlipAndConvert2d(Array input) {
            using (MyStopWatch.Measure("FlipAndConvert2d")) {
                if (input.GetType() == typeof(byte[,])) {
                    return Transpose((byte[,])input);
                } else if (input.GetType() == typeof(short[,])) {
                    return Transpose((short[,])input);
                } else if (input.GetType() == typeof(ushort[,])) {
                    return Transpose((ushort[,])input);
                } else if (input.GetType() == typeof(uint[,])) {
                    return Transpose((uint[,])input);
                } else if (input.GetType() == typeof(int[,])) {
                    return Transpose((int[,])input);
                } else {
                    throw new NotSupportedException("Unsupported data type");
                }
            }
        }

        private static int[] FlipAndProcessAsInt(int[,] arr, int width, int height, int length) {
            int[] flatArray = new int[length];
            int value;
            unsafe {
                fixed (int* ptr = arr) {
                    int idx = 0, row = 0;
                    for (int i = 0; i < length; i++) {
                        value = (int)ptr[i];

                        idx = ((i % height) * width) + row;
                        if ((i % (height)) == (height - 1)) row++;

                        int b = value;
                        flatArray[idx] = b;
                    }
                }
            }
            return flatArray;
        }
    }

    public class RAWExposureData : BaseExposureData {
        private readonly byte[] rawBytes;
        private readonly IRawConverter rawConverter;
        private readonly string rawType;
        private readonly bool bitScaling;

        public RAWExposureData(
            IRawConverter rawConverter,
            byte[] rawBytes,
            string rawType,
            int bitDepth,
            bool bitScaling,
            ImageMetaData metaData,
            IImageDataFactory imageDataFactory)
            : base(bitDepth, metaData, imageDataFactory) {
            this.rawConverter = rawConverter;
            this.rawBytes = rawBytes;
            this.rawType = rawType;
            this.bitScaling = bitScaling;
        }

        /// <summary>
        /// Set by a driver that never touches the array again after it was handed over. The image then keeps it instead of a copy.
        /// </summary>
        internal bool OwnsRawBytes { get; set; }

        [Obsolete("Use the constructor with the bitScaling parameter.")]
        public RAWExposureData(
            IRawConverter rawConverter,
            byte[] rawBytes,
            string rawType,
            int bitDepth,
            ImageMetaData metaData,
            IImageDataFactory imageDataFactory)
            : this(rawConverter, rawBytes, rawType, bitDepth, bitScaling: false, metaData, imageDataFactory) {
        }

        public override async Task<IImageData> ToImageData(IProgress<ApplicationStatus> progress = default, CancellationToken cancelToken = default) {
            try {
                progress?.Report(new ApplicationStatus { Status = Loc.Instance["LblPrepareExposure"] });
                using (var memoryStream = OwnsRawBytes ? new RawBytesStream(this.rawBytes) : new System.IO.MemoryStream(this.rawBytes)) {
                    var data = await this.rawConverter.Convert(
                        s: memoryStream,
                        rawType: this.rawType,
                        bitDepth: this.BitDepth,
                        bitScaling: this.bitScaling,
                        metaData: this.MetaData,
                        token: cancelToken);
                    return data;
                }
            } finally {
                progress?.Report(new ApplicationStatus { Status = string.Empty });
            }
        }
    }

    public class ExposureDataFactory : IExposureDataFactory {
        protected readonly IImageDataFactory imageDataFactory;
        protected readonly IProfileService profileService;
        protected readonly IPluggableBehaviorSelector<IStarDetection> starDetectionSelector;
        protected readonly IPluggableBehaviorSelector<IStarAnnotator> starAnnotatorSelector;

        public ExposureDataFactory(IImageDataFactory imageDataFactory, IProfileService profileService, IPluggableBehaviorSelector<IStarDetection> starDetectionSelector, IPluggableBehaviorSelector<IStarAnnotator> starAnnotatorSelector) {
            this.imageDataFactory = imageDataFactory;
            this.profileService = profileService;
            this.starDetectionSelector = starDetectionSelector;
            this.starAnnotatorSelector = starAnnotatorSelector;
        }

        public CachedExposureData CreateCachedExposureData(IImageData imageData) {
            return new CachedExposureData(imageData, imageDataFactory);
        }

        public Flipped2DExposureData CreateFlipped2DExposureData(Array flipped2DArray, int bitDepth, bool isBayered, ImageMetaData metaData) {
            return new Flipped2DExposureData(flipped2DArray, bitDepth, isBayered, metaData, imageDataFactory, profileService.ActiveProfile.CameraSettings.ASCOMCreate32BitData);
        }

        internal Flipped2DExposureData CreateFlipped2DExposureData(ushort[] rows, int width, int height, int bitDepth, bool isBayered, ImageMetaData metaData) {
            return new Flipped2DExposureData(rows, width, height, bitDepth, isBayered, metaData, imageDataFactory, profileService.ActiveProfile.CameraSettings.ASCOMCreate32BitData);
        }

        public RAWExposureData CreateRAWExposureData(byte[] rawBytes, string rawType, int bitDepth, ImageMetaData metaData) {
            return new RAWExposureData(RawConverterFactory.CreateInstance(imageDataFactory), rawBytes, rawType, bitDepth, profileService.ActiveProfile.CameraSettings.BitScaling, metaData, imageDataFactory);
        }

#pragma warning disable CS0618
        [Obsolete("RAW converter selection is obsolete. Use CreateRAWExposureData without the converter argument.")]
        public RAWExposureData CreateRAWExposureData(RawConverterEnum converter, byte[] rawBytes, string rawType, int bitDepth, ImageMetaData metaData) {
            return CreateRAWExposureData(rawBytes, rawType, bitDepth, metaData);
        }
#pragma warning restore CS0618

        public ImageArrayExposureData CreateImageArrayExposureData(ushort[] input, int width, int height, int bitDepth, bool isBayered, ImageMetaData metaData) {
            return new ImageArrayExposureData(input, width, height, bitDepth, isBayered, metaData, imageDataFactory);
        }
        public ImageArrayExposureData CreateImageArrayExposureDataInt(int[] input, int width, int height, int bitDepth, bool isBayered, ImageMetaData metaData) {
            return new ImageArrayExposureData(input, width, height, bitDepth, isBayered, metaData, imageDataFactory);
        }

        public Task<ImageArrayExposureData> CreateImageArrayExposureDataFromBitmapSource(BitmapSource source) {
            return ImageArrayExposureData.FromBitmapSource(source, imageDataFactory);
        }

        public Task<IRenderedImage> CreateRenderedImageFromBitmapSource(BitmapSource source, bool calculateStatistics = false) {
            return RenderedImage.FromBitmapSource(source, this, profileService, starDetectionSelector.GetBehavior(), starAnnotatorSelector.GetBehavior(), calculateStatistics);
        }
    }
}