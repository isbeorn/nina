#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Enum;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using System.IO;

namespace NINA.Benchmark.ImagePipeline {

    /// <summary>
    /// One input frame plus the intermediate results that several stages start from. Intermediates are created by the
    /// production code on first use and are never part of a measurement.
    /// </summary>
    internal sealed class ProbeImage {
        public const double StretchFactor = 0.2d;
        public const double BlackClipping = -2.8d;
        private const int DslrBitDepth = 14;

        private static readonly string[] RawExtensions = { ".cr2", ".cr3", ".nef", ".raf", ".raw", ".pef", ".dng", ".arw", ".orf", ".rw2" };

        private readonly ProbeServices services;
        private readonly Lazy<Task<IRenderedImage>> stretched;
        private readonly Lazy<Task<StarDetectionResult>> stars;

        private ProbeImage(ProbeServices services, string name, string? path, SensorType pattern, IImageData data) {
            this.services = services;
            Name = name;
            SourcePath = path;
            Pattern = pattern;
            Data = data;
            stretched = new Lazy<Task<IRenderedImage>>(() => Render().Stretch(StretchFactor, BlackClipping, unlinked: IsColor));
            stars = new Lazy<Task<StarDetectionResult>>(async () => {
                var image = await stretched.Value;
                var parameters = new StarDetectionParams { Sensitivity = StarSensitivityEnum.High };
                return await services.StarDetection.Detect(image, image.Image.Format, parameters, null, CancellationToken.None);
            });
        }

        public string Name { get; }

        /// <summary>
        /// Null when the pixels were derived from the file instead of being its content.
        /// </summary>
        public string? SourcePath { get; }

        public SensorType Pattern { get; }

        public bool IsColor => Pattern != SensorType.Monochrome;

        public bool IsRaw => SourcePath != null && IsRawFile(SourcePath);

        public IImageData Data { get; }

        public ushort[] Pixels => Data.Data.FlatArray;

        public int Width => Data.Properties.Width;

        public int Height => Data.Properties.Height;

        public int BitDepth => Data.Properties.BitDepth;

        public Task<IRenderedImage> Stretched => stretched.Value;

        public Task<StarDetectionResult> Stars => stars.Value;

        public static bool IsSupported(string path) {
            return Path.GetExtension(path).ToLowerInvariant() is ".fit" or ".fits" or ".fts" or ".fz" or ".xisf" or ".tif" or ".tiff"
                || IsRawFile(path);
        }

        /// <summary>
        /// A spec is a file name relative to the corpus followed by any number of modifiers, applied in order:
        /// @RGGB declares the Bayer pattern of a frame without a usable header, @mono ignores the header,
        /// @synthetic-RGGB turns a mono frame into a mosaic, @crop=1553x1001+1+0 cuts out a region and
        /// @tile=9576x6388 extends the frame by reflection. The last two keep the Bayer phase consistent.
        /// </summary>
        public static async Task<ProbeImage> LoadAsync(ProbeServices services, string corpus, string spec) {
            var parts = spec.Split('@');
            var path = Path.GetFullPath(Path.Combine(corpus, parts[0]));
            var source = await LoadAsync(services, path, isBayered: false);
            var metaData = source.MetaData;
            var frame = new Frame(
                source.Data.FlatArray,
                source.Properties.Width,
                source.Properties.Height,
                BayerPatternUtility.ApplyOffsets(metaData.Camera.SensorType, metaData.Camera.BayerOffsetX, metaData.Camera.BayerOffsetY));

            foreach (var modifier in parts[1..]) {
                frame = frame.Apply(modifier);
            }

            var pattern = frame.Pattern == SensorType.Color ? SensorType.Monochrome : frame.Pattern;
            CompleteMetaData(metaData, pattern);

            var isSource = ReferenceEquals(frame.Pixels, source.Data.FlatArray);
            var data = services.Images.CreateBaseImageData(
                isSource ? new ImageArray(frame.Pixels, source.Data.RAWData, source.Data.RAWType) : new ImageArray(frame.Pixels),
                frame.Width,
                frame.Height,
                source.Properties.BitDepth,
                pattern != SensorType.Monochrome,
                metaData);
            await data.Statistics;
            return new ProbeImage(services, spec, isSource ? path : null, pattern, data);
        }

        /// <summary>
        /// The same frame in a new pixel array and without intermediate results, like the next exposure of a camera.
        /// </summary>
        public async Task<ProbeImage> CopyAsync() {
            var pixels = new ImageArray((ushort[])Pixels.Clone(), Data.Data.RAWData, Data.Data.RAWType);
            var data = services.Images.CreateBaseImageData(pixels, Width, Height, BitDepth, IsColor, Data.MetaData);
            await data.Statistics;
            return new ProbeImage(services, Name, SourcePath, Pattern, data);
        }

        public static Task<IImageData> LoadAsync(ProbeServices services, string path, bool isBayered) {
            return services.Images.CreateFromFile(path, IsRawFile(path) ? DslrBitDepth : 16, isBayered);
        }

        public IExposureData CreateRawExposure(byte[] file) {
            return services.Exposures.CreateRAWExposureData(file, Path.GetExtension(SourcePath!).ToLowerInvariant()[1..], DslrBitDepth, new ImageMetaData());
        }

        /// <summary>
        /// Same sequence as ImageControlVM.PrepareImage with the default profile up to the stretch.
        /// </summary>
        public IRenderedImage Render() {
            var rendered = Data.RenderImage();
            return IsColor ? rendered.Debayer(saveColorChannels: true, saveLumChannel: true, bayerPattern: Pattern) : rendered;
        }

        private static bool IsRawFile(string path) {
            return RawExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());
        }

        /// <summary>
        /// Every written header has to be reproducible and populated, also for sources without metadata.
        /// </summary>
        private static void CompleteMetaData(ImageMetaData metaData, SensorType pattern) {
            metaData.Camera.SensorType = pattern;
            metaData.Camera.BayerOffsetX = 0;
            metaData.Camera.BayerOffsetY = 0;

            if (metaData.Image.ExposureStart == DateTime.MinValue) {
                var start = new DateTime(2026, 1, 2, 3, 4, 5, 678, DateTimeKind.Utc);
                metaData.Image.SetExposureTimes(start, start.AddSeconds(60));
                metaData.Image.ExposureTime = 60;
                metaData.Image.ImageType = "LIGHT";
            }
        }

        private sealed record Frame(ushort[] Pixels, int Width, int Height, SensorType Pattern) {

            public Frame Apply(string modifier) {
                if (modifier.StartsWith("crop=", StringComparison.OrdinalIgnoreCase)) {
                    var region = modifier[5..].Split('x', '+').Select(int.Parse).ToArray();
                    var x = region.Length > 2 ? region[2] : 0;
                    var y = region.Length > 3 ? region[3] : 0;
                    return Crop(region[0], region[1], x, y);
                }
                if (modifier.StartsWith("tile=", StringComparison.OrdinalIgnoreCase)) {
                    var size = modifier[5..].Split('x').Select(int.Parse).ToArray();
                    return Tile(size[0], size[1]);
                }
                if (modifier.StartsWith("synthetic-", StringComparison.OrdinalIgnoreCase)) {
                    return ToMosaic(Enum.Parse<SensorType>(modifier[10..], ignoreCase: true));
                }
                return this with { Pattern = modifier.Equals("mono", StringComparison.OrdinalIgnoreCase) ? SensorType.Monochrome : Enum.Parse<SensorType>(modifier, ignoreCase: true) };
            }

            private Frame Crop(int width, int height, int left, int top) {
                if (left + width > Width || top + height > Height) {
                    throw new ArgumentException($"Crop {width}x{height}+{left}+{top} exceeds {Width}x{Height}.");
                }

                var pixels = new ushort[width * height];
                for (var y = 0; y < height; y++) {
                    Array.Copy(Pixels, ((top + y) * Width) + left, pixels, y * width, width);
                }
                return new Frame(pixels, width, height, BayerPatternUtility.ApplyOffsets(Pattern, left, top));
            }

            /// <summary>
            /// Reflecting without repeating the edge maps even to even and odd to odd coordinates.
            /// </summary>
            private Frame Tile(int width, int height) {
                static int Reflect(int position, int length) {
                    var offset = position % (2 * (length - 1));
                    return offset < length ? offset : (2 * (length - 1)) - offset;
                }

                var columns = Enumerable.Range(0, width).Select(x => Reflect(x, Width)).ToArray();
                var pixels = new ushort[width * height];
                for (var y = 0; y < height; y++) {
                    var source = Pixels.AsSpan(Reflect(y, Height) * Width, Width);
                    var target = pixels.AsSpan(y * width, width);
                    for (var x = 0; x < width; x++) {
                        target[x] = source[columns[x]];
                    }
                }
                return new Frame(pixels, width, height, Pattern);
            }

            private Frame ToMosaic(SensorType pattern) {
                var gains = pattern.ToString().Select(channel => channel switch {
                    'R' => 141,
                    'G' => 256,
                    'B' => 179,
                    _ => throw new ArgumentException($"No mosaic for {pattern}.")
                }).ToArray();

                var pixels = new ushort[Pixels.Length];
                for (var i = 0; i < pixels.Length; i++) {
                    var x = i % Width;
                    var y = i / Width;
                    pixels[i] = (ushort)((Pixels[i] * gains[((y & 1) * 2) + (x & 1)]) >> 8);
                }
                return this with { Pixels = pixels, Pattern = pattern };
            }
        }
    }
}
