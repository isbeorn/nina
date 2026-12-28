#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Enum;
using NINA.Image.FileFormat;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.Benchmark.ImagePipeline {

    /// <summary>
    /// The stage catalogue. Stage names are stable identifiers in result files.
    /// </summary>
    internal sealed class ImagePipelineStages {
        private readonly ProbeServices services;
        private readonly ProbeImage image;
        private readonly string workDirectory;
        private readonly bool collectPerFrame;
        private readonly Lazy<int[]> int32Pixels;

        public ImagePipelineStages(ProbeServices services, ProbeImage image, string workDirectory, bool collectPerFrame) {
            this.services = services;
            this.image = image;
            this.workDirectory = workDirectory;
            this.collectPerFrame = collectPerFrame;
            int32Pixels = new Lazy<int[]>(CreateInt32Pixels);
        }

        public IEnumerable<ProbeStage> Create() {
            return Load()
                .Concat(Ingest())
                .Concat(Statistics())
                .Concat(Render())
                .Concat(Detect())
                .Concat(DetectMatrix())
                .Concat(Consumers())
                .Concat(SaveFits())
                .Concat(SaveXisf())
                .Concat(SaveTiff())
                .Concat(SaveRaw())
                .Concat(SaveMatrix())
                .Concat(EndToEnd());
        }

        private IEnumerable<ProbeStage> Load() {
            if (image.SourcePath != null) {
                yield return ProbeStage.CreateAsync("load/source", () => image.SourcePath, path => ProbeImage.LoadAsync(services, path, image.IsColor));
            }
            yield return LoadSaved("fits", new FileSaveInfo { FITSUseLegacyWriter = false });
            yield return LoadSaved("fits-rice", new FileSaveInfo { FITSUseLegacyWriter = false, FITSCompressionType = FITSCompressionTypeEnum.RICE });
            yield return LoadSaved("xisf", new FileSaveInfo { FileType = FileTypeEnum.XISF });
            yield return LoadSaved("xisf-sha256", new FileSaveInfo { FileType = FileTypeEnum.XISF, XISFChecksumType = XISFChecksumTypeEnum.SHA256 });
            foreach (var compression in Enum.GetValues<XISFCompressionTypeEnum>().Where(value => value is not XISFCompressionTypeEnum.NONE and not XISFCompressionTypeEnum.LZ4HC)) {
                yield return LoadSaved($"xisf-{Name(compression)}", new FileSaveInfo { FileType = FileTypeEnum.XISF, XISFCompressionType = compression });
                yield return LoadSaved($"xisf-{Name(compression)}-shuffle", new FileSaveInfo { FileType = FileTypeEnum.XISF, XISFCompressionType = compression, XISFByteShuffling = true });
            }
            yield return LoadSaved("tiff", new FileSaveInfo { FileType = FileTypeEnum.TIFF });
        }

        private ProbeStage LoadSaved(string name, FileSaveInfo format) {
            var directory = Path.Combine(workDirectory, "load", name);
            var file = new Lazy<Task<string>>(async () => {
                if (Directory.Exists(directory)) {
                    Directory.Delete(directory, recursive: true);
                }
                return (await SaveAsync(image.Data, WithTarget(format, directory))).Path;
            });
            return ProbeStage.CreateAsync($"load/{name}", () => file.Value, path => ProbeImage.LoadAsync(services, path, image.IsColor));
        }

        private IEnumerable<ProbeStage> Ingest() {
            yield return Exposure("ushort", () => image.Pixels, pixels => services.Exposures.CreateImageArrayExposureData(pixels, image.Width, image.Height, image.BitDepth, image.IsColor, image.Data.MetaData));
            yield return Exposure("int32", () => int32Pixels.Value, pixels => services.Exposures.CreateImageArrayExposureDataInt(pixels, image.Width, image.Height, image.BitDepth, image.IsColor, image.Data.MetaData));
            yield return Flipped("flip-int32", index => int32Pixels.Value[index]);
            yield return Flipped("flip-int32-keep32", index => int32Pixels.Value[index], create32BitData: true);
            yield return Flipped("flip-uint32", index => (uint)image.Pixels[index]);
            yield return Flipped("flip-ushort", index => image.Pixels[index]);
            yield return Flipped("flip-short", index => (short)image.Pixels[index]);
            yield return Flipped("flip-byte", index => (byte)(image.Pixels[index] >> 8));
            yield return FromBitmap("bitmap-gray16", PixelFormats.Gray16, () => image.Pixels);
            yield return FromBitmap("bitmap-gray8", PixelFormats.Gray8, () => Array.ConvertAll(image.Pixels, pixel => (byte)(pixel >> 8)));
            yield return FromBitmap("bitmap-bgr24", PixelFormats.Bgr24, CreateBgrPixels);
            yield return ProbeStage.Create(
                "ingest/bit-shift",
                () => Task.FromResult((ushort[])image.Pixels.Clone()),
                pixels => {
                    ImageUtility.BitShiftLeftInPlace(pixels, 2);
                    return pixels;
                });

            if (image.IsRaw) {
                yield return RawExposure("raw", bitScaling: false);
                yield return RawExposure("raw-bitscaling", bitScaling: true);
            }
        }

        /// <summary>
        /// The conversion of 32 bit data is deferred to the first FlatArray access, so that access is part of the stage.
        /// </summary>
        private static ProbeStage Exposure<TInput>(string name, Func<TInput> prepare, Func<TInput, IExposureData> create) {
            return ProbeStage.CreateAsync($"ingest/{name}", prepare, async input => {
                var data = await create(input).ToImageData();
                _ = data.Data.FlatArray;
                return data;
            });
        }

        private ProbeStage Flipped<TPixel>(string name, Func<int, TPixel> getPixel, bool create32BitData = false) where TPixel : struct {
            var source = new Lazy<TPixel[,]>(() => {
                var pixels = new TPixel[image.Width, image.Height];
                for (var x = 0; x < image.Width; x++) {
                    for (var y = 0; y < image.Height; y++) {
                        pixels[x, y] = getPixel(x + (y * image.Width));
                    }
                }
                return pixels;
            });
            return Exposure(name, () => source.Value, pixels => {
                services.Profile.ActiveProfile.CameraSettings.ASCOMCreate32BitData = create32BitData;
                return services.Exposures.CreateFlipped2DExposureData(pixels, image.BitDepth, image.IsColor, image.Data.MetaData);
            });
        }

        private ProbeStage FromBitmap(string name, PixelFormat format, Func<Array> getPixels) {
            var source = new Lazy<BitmapSource>(() => {
                var stride = ((image.Width * format.BitsPerPixel) + 7) / 8;
                var bitmap = BitmapSource.Create(image.Width, image.Height, 96, 96, format, null, getPixels(), stride);
                bitmap.Freeze();
                return bitmap;
            });
            return ProbeStage.CreateAsync($"ingest/{name}", () => source.Value, async bitmap => (await services.Exposures.CreateRenderedImageFromBitmapSource(bitmap)).RawImageData);
        }

        private ProbeStage RawExposure(string name, bool bitScaling) {
            var file = new Lazy<byte[]>(() => File.ReadAllBytes(image.SourcePath!));
            return Exposure(name, () => file.Value, bytes => {
                services.Profile.ActiveProfile.CameraSettings.BitScaling = bitScaling;
                return image.CreateRawExposure(bytes);
            });
        }

        private IEnumerable<ProbeStage> Statistics() {
            yield return ProbeStage.Create("statistics/create", () => ImageStatistics.Create(image.Data));
        }

        private IEnumerable<ProbeStage> Render() {
            var rendered = new Lazy<IRenderedImage>(() => image.Data.RenderImage());
            yield return ProbeStage.Create("render/gray16", () => image.Data.RenderImage());
            yield return ProbeStage.CreateAsync("render/stretch", () => rendered.Value, input => input.Stretch(ProbeImage.StretchFactor, ProbeImage.BlackClipping, unlinked: false));

            if (!image.IsColor) {
                yield break;
            }

            foreach (var (name, color, luminance) in new[] { ("plain", false, false), ("lum", false, true), ("color", true, false), ("color-lum", true, true) }) {
                yield return ProbeStage.Create(
                    $"render/debayer-{name}",
                    () => Task.FromResult(rendered.Value),
                    input => input.Debayer(saveColorChannels: color, saveLumChannel: luminance, bayerPattern: image.Pattern));
            }

            // A build can postpone parts of the debayering to the stretch, so only both together are comparable.
            yield return ProbeStage.CreateAsync("render/debayer-stretch", () => rendered.Value, input => input
                .Debayer(saveColorChannels: true, saveLumChannel: true, bayerPattern: image.Pattern)
                .Stretch(ProbeImage.StretchFactor, ProbeImage.BlackClipping, unlinked: true));

            var debayered = new Lazy<IRenderedImage>(image.Render);
            yield return ProbeStage.CreateAsync("render/stretch-linked", () => debayered.Value, input => input.Stretch(ProbeImage.StretchFactor, ProbeImage.BlackClipping, unlinked: false));
            yield return ProbeStage.CreateAsync("render/stretch-unlinked", () => debayered.Value, input => input.Stretch(ProbeImage.StretchFactor, ProbeImage.BlackClipping, unlinked: true));
            yield return ProbeStage.Create("render/rerender", () => image.Stretched, input => input.ReRender());
        }

        private IEnumerable<ProbeStage> Detect() {
            foreach (var sensitivity in Enum.GetValues<StarSensitivityEnum>()) {
                yield return Detect("detect", sensitivity, NoiseReductionEnum.None);
            }
            foreach (var noiseReduction in Enum.GetValues<NoiseReductionEnum>().Where(value => value != NoiseReductionEnum.None)) {
                yield return Detect("detect", StarSensitivityEnum.High, noiseReduction);
            }

            yield return DetectStage("detect/autofocus-crop", () => Task.FromResult(new StarDetectionParams {
                Sensitivity = StarSensitivityEnum.High,
                IsAutoFocus = true,
                UseROI = true,
                InnerCropRatio = 0.6
            }));
            yield return DetectStage("detect/autofocus-ring-brightest", () => Task.FromResult(new StarDetectionParams {
                Sensitivity = StarSensitivityEnum.High,
                IsAutoFocus = true,
                UseROI = true,
                InnerCropRatio = 0.3,
                OuterCropRatio = 0.9,
                NumberOfAFStars = 10
            }));
            yield return DetectStage("detect/autofocus-match", async () => new StarDetectionParams {
                Sensitivity = StarSensitivityEnum.High,
                IsAutoFocus = true,
                NumberOfAFStars = 10,
                MatchStarPositions = (await image.Stars).StarList.Take(10).Select(star => star.Position).ToList()
            });
        }

        /// <summary>
        /// The remaining combinations are mostly of interest for equivalence checks.
        /// </summary>
        private IEnumerable<ProbeStage> DetectMatrix() {
            foreach (var sensitivity in new[] { StarSensitivityEnum.Normal, StarSensitivityEnum.Highest }) {
                foreach (var noiseReduction in Enum.GetValues<NoiseReductionEnum>().Where(value => value != NoiseReductionEnum.None)) {
                    yield return Detect("detect-matrix", sensitivity, noiseReduction);
                }
            }

            if (image.IsColor) {
                var withoutLuminance = new Lazy<Task<IRenderedImage>>(() => image.Data
                    .RenderImage()
                    .Debayer(saveColorChannels: false, saveLumChannel: false, bayerPattern: image.Pattern)
                    .Stretch(ProbeImage.StretchFactor, ProbeImage.BlackClipping, unlinked: false));
                yield return DetectStage(
                    "detect-matrix/linked-without-luminance",
                    () => Task.FromResult(new StarDetectionParams { Sensitivity = StarSensitivityEnum.High }),
                    withoutLuminance);
            }
        }

        private ProbeStage Detect(string group, StarSensitivityEnum sensitivity, NoiseReductionEnum noiseReduction) {
            return DetectStage(
                $"{group}/{Name(sensitivity)}-{Name(noiseReduction)}",
                () => Task.FromResult(new StarDetectionParams { Sensitivity = sensitivity, NoiseReduction = noiseReduction }));
        }

        private ProbeStage DetectStage(string name, Func<Task<StarDetectionParams>> createParameters, Lazy<Task<IRenderedImage>>? source = null) {
            return ProbeStage.CreateAsync(
                name,
                async () => (Image: await (source?.Value ?? image.Stretched), Parameters: await createParameters()),
                input => services.StarDetection.Detect(input.Image, input.Image.Image.Format, input.Parameters, null, CancellationToken.None));
        }

        private IEnumerable<ProbeStage> Consumers() {
            yield return Annotate("annotate/200", new StarDetectionParams(), maxStars: 200);
            yield return Annotate("annotate/unlimited-roi", new StarDetectionParams { UseROI = true, InnerCropRatio = 0.5, OuterCropRatio = 0.9 }, maxStars: -1);
            yield return ProbeStage.CreateAsync("thumbnail/create", () => image.Stretched, input => input.GetThumbnail());

            foreach (var method in new[] { ContrastDetectionMethodEnum.Sobel, ContrastDetectionMethodEnum.Laplace }) {
                foreach (var noiseReduction in Enum.GetValues<NoiseReductionEnum>()) {
                    yield return Contrast($"{Name(method)}-{Name(noiseReduction)}", new ContrastDetectionParams { Method = method, NoiseReduction = noiseReduction });
                }
            }
            yield return Contrast("sobel-crop", new ContrastDetectionParams { Method = ContrastDetectionMethodEnum.Sobel, UseROI = true, InnerCropRatio = 0.5 });

            foreach (var size in new[] { 200, 800 }) {
                yield return ProbeStage.Create($"bahtinov/{size}", () => image.Stretched, input => {
                    var area = new Int32Rect((image.Width - size) / 2, (image.Height - size) / 2, size, size);
                    return new BahtinovAnalysis(new CroppedBitmap(input.Image, area), Colors.Black).GrabBahtinov();
                });
            }
        }

        private ProbeStage Annotate(string name, StarDetectionParams parameters, int maxStars) {
            return ProbeStage.CreateAsync(
                name,
                async () => (Image: await image.Stretched, Stars: await image.Stars),
                input => services.StarAnnotator.GetAnnotatedImage(parameters, input.Stars, input.Image.Image, maxStars));
        }

        private ProbeStage Contrast(string name, ContrastDetectionParams parameters) {
            return ProbeStage.CreateAsync($"contrast/{name}", () => image.Stretched, input => new ContrastDetection().Measure(input, parameters, null, CancellationToken.None));
        }

        private IEnumerable<ProbeStage> SaveFits() {
            yield return Save("save-fits/legacy", new FileSaveInfo { FITSUseLegacyWriter = true });
            foreach (var compression in Enum.GetValues<FITSCompressionTypeEnum>()) {
                yield return Save($"save-fits/{Name(compression)}", new FileSaveInfo { FITSUseLegacyWriter = false, FITSCompressionType = compression, FITSAddFzExtension = true });
            }
            yield return SaveInt32("save-fits/int32", new FileSaveInfo { FITSUseLegacyWriter = false });
        }

        private IEnumerable<ProbeStage> SaveXisf() {
            foreach (var compression in Enum.GetValues<XISFCompressionTypeEnum>()) {
                yield return Save($"save-xisf/{Name(compression)}", new FileSaveInfo { FileType = FileTypeEnum.XISF, XISFCompressionType = compression });
                if (compression != XISFCompressionTypeEnum.NONE) {
                    yield return Save($"save-xisf/{Name(compression)}-shuffle", new FileSaveInfo { FileType = FileTypeEnum.XISF, XISFCompressionType = compression, XISFByteShuffling = true });
                }
            }
            yield return SaveInt32("save-xisf/int32", new FileSaveInfo { FileType = FileTypeEnum.XISF });

            foreach (var checksum in Enum.GetValues<XISFChecksumTypeEnum>().Where(value => value != XISFChecksumTypeEnum.NONE)) {
                yield return Save($"save-xisf-checksum/{Name(checksum)}", new FileSaveInfo { FileType = FileTypeEnum.XISF, XISFChecksumType = checksum });
            }
        }

        /// <summary>
        /// Every remaining format combination. It exists for equivalence checks on small frames.
        /// </summary>
        private IEnumerable<ProbeStage> SaveMatrix() {
            foreach (var compression in Enum.GetValues<XISFCompressionTypeEnum>()) {
                foreach (var shuffle in compression == XISFCompressionTypeEnum.NONE ? new[] { false } : new[] { false, true }) {
                    foreach (var checksum in Enum.GetValues<XISFChecksumTypeEnum>()) {
                        var name = $"{Name(compression)}{(shuffle ? "-shuffle" : string.Empty)}-{Name(checksum)}";
                        var format = new FileSaveInfo {
                            FileType = FileTypeEnum.XISF,
                            XISFCompressionType = compression,
                            XISFByteShuffling = shuffle,
                            XISFChecksumType = checksum
                        };
                        yield return Save($"save-matrix/xisf-{name}", format);
                        if (checksum is XISFChecksumTypeEnum.NONE or XISFChecksumTypeEnum.SHA256) {
                            yield return SaveInt32($"save-matrix/xisf-int32-{name}", format);
                        }
                    }
                }
            }

            foreach (var compression in Enum.GetValues<FITSCompressionTypeEnum>()) {
                yield return SaveInt32($"save-matrix/fits-int32-{Name(compression)}", new FileSaveInfo { FITSUseLegacyWriter = false, FITSCompressionType = compression, FITSAddFzExtension = true });
                yield return Save($"save-matrix/fits-{Name(compression)}-without-fz", new FileSaveInfo { FITSUseLegacyWriter = false, FITSCompressionType = compression });
                yield return Save($"save-matrix/fits-legacy-{Name(compression)}", new FileSaveInfo { FITSUseLegacyWriter = true, FITSCompressionType = compression, FITSAddFzExtension = true });
            }
            yield return SaveInt32("save-matrix/fits-int32-legacy", new FileSaveInfo { FITSUseLegacyWriter = true });
            yield return SaveInt32("save-matrix/tiff-int32", new FileSaveInfo { FileType = FileTypeEnum.TIFF });
        }

        private IEnumerable<ProbeStage> SaveTiff() {
            foreach (var compression in Enum.GetValues<TIFFCompressionTypeEnum>()) {
                yield return Save($"save-tiff/{Name(compression)}", new FileSaveInfo { FileType = FileTypeEnum.TIFF, TIFFCompressionType = compression });
            }
        }

        private IEnumerable<ProbeStage> SaveRaw() {
            if (image.IsRaw) {
                yield return Save("save-raw/native", new FileSaveInfo { SaveNativeCameraRaw = true }, forceFileType: false);
            }
        }

        private ProbeStage Save(string name, FileSaveInfo format, bool forceFileType = true) {
            return ProbeStage.CreateAsync(name, () => WithTarget(format, SaveDirectory), info => SaveAsync(image.Data, info, forceFileType));
        }

        private ProbeStage SaveInt32(string name, FileSaveInfo format) {
            var data = new Lazy<IImageData>(() => services.Images.CreateBaseImageData(
                new ImageArrayInt(int32Pixels.Value), image.Width, image.Height, image.BitDepth, image.IsColor, image.Data.MetaData));
            return ProbeStage.CreateAsync(name, () => (Data: data.Value, Info: WithTarget(format, SaveDirectory)), input => SaveAsync(input.Data, input.Info));
        }

        /// <summary>
        /// One frame through the default application flow. It ends with the per-frame collection of ImageControlVM,
        /// the history thumbnail and the save, which waits for the analysis.
        /// </summary>
        private IEnumerable<ProbeStage> EndToEnd() {
            var rawFile = new Lazy<byte[]>(() => File.ReadAllBytes(image.SourcePath!));
            yield return new ProbeStage(
                "end-to-end/frame",
                () => {
                    services.Profile.ActiveProfile.CameraSettings.BitScaling = false;
                    return Task.FromResult<object?>(image.IsRaw
                        ? image.CreateRawExposure((byte[])rawFile.Value.Clone())
                        : services.Exposures.CreateImageArrayExposureData((ushort[])image.Pixels.Clone(), image.Width, image.Height, image.BitDepth, image.IsColor, image.Data.MetaData));
                },
                input => ProcessFrameAsync((IExposureData)input!),
                IsFrameLoop: true);
        }

        private async Task<object?> ProcessFrameAsync(IExposureData exposure) {
            var data = await exposure.ToImageData();
            var statistics = await data.Statistics;
            var rendered = data.RenderImage();
            if (image.IsColor) {
                rendered = rendered.Debayer(saveColorChannels: true, saveLumChannel: true, bayerPattern: image.Pattern);
            }

            var processed = await rendered.Stretch(ProbeImage.StretchFactor, ProbeImage.BlackClipping, unlinked: image.IsColor);
            processed = await processed.DetectStars(annotateImage: true, StarSensitivityEnum.High, NoiseReductionEnum.None);
            if (collectPerFrame) {
                GC.Collect();
            }

            var thumbnail = await processed.GetThumbnail();
            var file = await SaveAsync(data, WithTarget(new FileSaveInfo(services.Profile), SaveDirectory), forceFileType: false);
            return new Dictionary<string, object?> {
                ["statistics"] = statistics,
                ["image"] = processed.Image,
                ["analysis"] = data.StarDetectionAnalysis,
                ["thumbnail"] = thumbnail,
                ["file"] = file
            };
        }

        private string SaveDirectory => Path.Combine(workDirectory, "save");

        private static async Task<SavedFile> SaveAsync(IImageData data, FileSaveInfo info, bool forceFileType = true) {
            return new SavedFile(await data.SaveToDisk(info, CancellationToken.None, forceFileType));
        }

        /// <summary>
        /// Saving modifies the passed instance, so every call needs a new one.
        /// </summary>
        private static FileSaveInfo WithTarget(FileSaveInfo format, string directory) {
            return new FileSaveInfo {
                FilePath = directory,
                FilePattern = "frame",
                FileType = format.FileType,
                TIFFCompressionType = format.TIFFCompressionType,
                XISFCompressionType = format.XISFCompressionType,
                XISFChecksumType = format.XISFChecksumType,
                XISFByteShuffling = format.XISFByteShuffling,
                FITSCompressionType = format.FITSCompressionType,
                FITSAddFzExtension = format.FITSAddFzExtension,
                FITSUseLegacyWriter = format.FITSUseLegacyWriter,
                SaveNativeCameraRaw = format.SaveNativeCameraRaw
            };
        }

        /// <summary>
        /// Contains a few values outside of the 16 bit range, because their conversion is part of the contract.
        /// </summary>
        private int[] CreateInt32Pixels() {
            var pixels = Array.ConvertAll(image.Pixels, pixel => (int)pixel);
            for (var i = 0; i < pixels.Length; i += 100_003) {
                pixels[i] = (i & 1) == 0 ? ushort.MaxValue + 1 + (i % 1000) : -1 - (i % 1000);
            }
            return pixels;
        }

        private byte[] CreateBgrPixels() {
            var bytes = new byte[image.Pixels.Length * 3];
            for (var i = 0; i < image.Pixels.Length; i++) {
                bytes[i * 3] = (byte)(image.Pixels[i] >> 8);
                bytes[(i * 3) + 1] = (byte)image.Pixels[i];
                bytes[(i * 3) + 2] = (byte)(image.Pixels[i] >> 4);
            }
            return bytes;
        }

        private static string Name<TEnum>(TEnum value) where TEnum : struct, Enum {
            return value.ToString().ToLowerInvariant().Replace('_', '-');
        }
    }
}
