#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Astrometry;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;

namespace NINA.Benchmark.ImagePipeline {

    internal sealed record SavedFile(string Path);

    /// <summary>
    /// Exact description of a stage output. Parts prefixed with <see cref="StarPrefix"/> are derived from star
    /// measurements and may be compared with a tolerance. Every other part has to match literally.
    /// </summary>
    internal sealed record Fingerprint(SortedDictionary<string, string> Parts, List<string>? Stars) {
        public const string StarPrefix = "stars.";

        public static readonly string[] StarFields = {
            "HFR", "FWHM", "Eccentricity", "X", "Y", "Average", "Max", "Background", "BoxX", "BoxY", "BoxWidth", "BoxHeight"
        };

        public static Fingerprint Of(object? output) {
            var builder = new Builder();
            builder.Add(string.Empty, output);
            return new Fingerprint(builder.Parts, builder.Stars);
        }

        public bool Matches(Fingerprint other) {
            return Parts.SequenceEqual(other.Parts)
                && (Stars ?? new List<string>()).SequenceEqual(other.Stars ?? new List<string>());
        }

        /// <summary>
        /// Coordinates expose the current time through their clock.
        /// </summary>
        private sealed class CoordinatesConverter : JsonConverter<Coordinates> {

            public override void WriteJson(JsonWriter writer, Coordinates? value, JsonSerializer serializer) {
                writer.WriteValue(value == null ? null : string.Create(CultureInfo.InvariantCulture, $"{value.RADegrees:R}|{value.Dec:R}|{value.Epoch}"));
            }

            public override Coordinates ReadJson(JsonReader reader, Type objectType, Coordinates? existingValue, bool hasExistingValue, JsonSerializer serializer) {
                throw new NotSupportedException();
            }
        }

        private sealed class Builder {
            private const int HashBufferSize = 4 * 1024 * 1024;

            public SortedDictionary<string, string> Parts { get; } = new(StringComparer.Ordinal);

            public List<string>? Stars { get; private set; }

            public void Add(string prefix, object? output) {
                switch (output) {
                    case null:
                        Parts[prefix + "value"] = "null";
                        break;
                    case Exception exception:
                        Parts[prefix + "exception"] = $"{exception.GetType().FullName}: {exception.Message}";
                        break;
                    case IReadOnlyDictionary<string, object?> composite:
                        foreach (var (name, value) in composite) {
                            Add($"{prefix}{name}.", value);
                        }
                        break;
                    case IRenderedImage rendered:
                        AddRenderedImage(prefix, rendered);
                        break;
                    case BitmapSource bitmap:
                        AddBitmap(prefix, bitmap);
                        break;
                    case IImageData imageData:
                        AddImageData(prefix, imageData);
                        break;
                    case IImageStatistics statistics:
                        AddStatistics(prefix, statistics);
                        break;
                    case StarDetectionResult result:
                        AddStarResult(result);
                        break;
                    case IStarDetectionAnalysis analysis:
                        AddStarAnalysis(analysis);
                        break;
                    case ContrastDetectionResult contrast:
                        Parts[prefix + "AverageContrast"] = Text(contrast.AverageContrast);
                        Parts[prefix + "ContrastStdev"] = Text(contrast.ContrastStdev);
                        break;
                    case BahtinovImage bahtinov:
                        Parts[prefix + "Distance"] = Text(bahtinov.Distance);
                        AddBitmap(prefix + "image.", bahtinov.Image);
                        break;
                    case SavedFile file:
                        AddFile(prefix, file.Path);
                        break;
                    case ushort[] pixels:
                        Parts[prefix + "sha256"] = Hash<ushort>(pixels);
                        break;
                    default:
                        throw new NotSupportedException($"No fingerprint for {output.GetType()}");
                }
            }

            private void AddRenderedImage(string prefix, IRenderedImage rendered) {
                AddBitmap(prefix + "image.", rendered.Image);
                if (rendered is not IDebayeredImage debayered) {
                    return;
                }

                Parts[prefix + "BayerPattern"] = debayered.BayerPattern.ToString();
                AddPixels(prefix + "lum", debayered.DebayeredData?.Lum);
                AddPixels(prefix + "red", debayered.DebayeredData?.Red);
                AddPixels(prefix + "green", debayered.DebayeredData?.Green);
                AddPixels(prefix + "blue", debayered.DebayeredData?.Blue);
            }

            private void AddBitmap(string prefix, BitmapSource? bitmap) {
                if (bitmap == null) {
                    Parts[prefix + "sha256"] = "null";
                    return;
                }

                var stride = ((bitmap.PixelWidth * bitmap.Format.BitsPerPixel) + 7) / 8;
                Parts[prefix + "format"] = bitmap.Format.ToString();
                Parts[prefix + "size"] = $"{bitmap.PixelWidth}x{bitmap.PixelHeight} stride {stride}";
                Parts[prefix + "dpi"] = $"{Text(bitmap.DpiX)}x{Text(bitmap.DpiY)}";
                Parts[prefix + "frozen"] = bitmap.IsFrozen.ToString();

                var rowsPerBlock = Math.Max(1, HashBufferSize / stride);
                var buffer = ArrayPool<byte>.Shared.Rent(rowsPerBlock * stride);
                try {
                    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    for (var row = 0; row < bitmap.PixelHeight; row += rowsPerBlock) {
                        var rows = Math.Min(rowsPerBlock, bitmap.PixelHeight - row);
                        bitmap.CopyPixels(new Int32Rect(0, row, bitmap.PixelWidth, rows), buffer, stride, 0);
                        hash.AppendData(buffer, 0, rows * stride);
                    }
                    Parts[prefix + "sha256"] = Convert.ToHexString(hash.GetHashAndReset());
                } finally {
                    ArrayPool<byte>.Shared.Return(buffer);
                }
            }

            private void AddImageData(string prefix, IImageData imageData) {
                var properties = imageData.Properties;
                Parts[prefix + "properties"] = $"{properties.Width}x{properties.Height} {properties.BitDepth} bit, bayered {properties.IsBayered}, gain {properties.Gain}, offset {properties.Offset}";
                Parts[prefix + "rawType"] = imageData.Data.RAWType ?? "null";
                Parts[prefix + "int32"] = imageData.Data.FlatArrayInt == null ? "null" : Hash<int>(imageData.Data.FlatArrayInt);
                Parts[prefix + "rawData"] = imageData.Data.RAWData == null ? "null" : Hash<byte>(imageData.Data.RAWData);
                AddPixels(prefix + "sha256", imageData.Data.FlatArray);

                Parts[prefix + "metaData"] = Hash<byte>(Encoding.UTF8.GetBytes(Serialize(imageData.MetaData)));
            }

            private static string Serialize(ImageMetaData metaData) {
                var json = JObject.FromObject(metaData, JsonSerializer.Create(new JsonSerializerSettings {
                    ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                    Culture = CultureInfo.InvariantCulture,
                    Converters = { new CoordinatesConverter() }
                }));

                // Both cards contain the time at which cfitsio wrote the file.
                json[nameof(ImageMetaData.GenericHeaders)]!
                    .Where(header => (string?)header["Key"] is "CHECKSUM" or "DATASUM")
                    .ToList()
                    .ForEach(header => header.Remove());
                return json.ToString(Formatting.None);
            }

            private void AddStatistics(string prefix, IImageStatistics statistics) {
                Parts[prefix + "BitDepth"] = Text(statistics.BitDepth);
                Parts[prefix + "StDev"] = Text(statistics.StDev);
                Parts[prefix + "Mean"] = Text(statistics.Mean);
                Parts[prefix + "Median"] = Text(statistics.Median);
                Parts[prefix + "MedianAbsoluteDeviation"] = Text(statistics.MedianAbsoluteDeviation);
                Parts[prefix + "Max"] = Text(statistics.Max);
                Parts[prefix + "MaxOccurrences"] = Text(statistics.MaxOccurrences);
                Parts[prefix + "Min"] = Text(statistics.Min);
                Parts[prefix + "MinOccurrences"] = Text(statistics.MinOccurrences);
                Parts[prefix + "Histogram"] = string.Join(';', statistics.Histogram.Select(point => $"{Text(point.X)}|{Text(point.Y)}"));
            }

            private void AddStarResult(StarDetectionResult result) {
                Parts[StarPrefix + "AverageHFR"] = Text(result.AverageHFR);
                Parts[StarPrefix + "AverageFWHM"] = Text(result.AverageFWHM);
                Parts[StarPrefix + "AverageEccentricity"] = Text(result.AverageEccentricity);
                Parts[StarPrefix + "HFRStdDev"] = Text(result.HFRStdDev);
                Parts[StarPrefix + "Brightest"] = result.BrightestStarPositions == null
                    ? "null"
                    : string.Join(';', result.BrightestStarPositions.Select(point => $"{Text(point.X)}|{Text(point.Y)}"));
                Parts["DetectedStars"] = Text(result.DetectedStars);
                AddStars(result.StarList);
            }

            private void AddStarAnalysis(IStarDetectionAnalysis analysis) {
                Parts[StarPrefix + "AverageHFR"] = Text(analysis.HFR);
                Parts[StarPrefix + "AverageFWHM"] = Text(analysis.FWHM);
                Parts[StarPrefix + "AverageEccentricity"] = Text(analysis.Eccentricity);
                Parts[StarPrefix + "HFRStdDev"] = Text(analysis.HFRStDev);
                Parts["units"] = $"{analysis.HFRUnit}, {analysis.FWHMUnit}, {analysis.HFRStDevUnit}";
                Parts["DetectedStars"] = Text(analysis.DetectedStars);
                AddStars(analysis.StarList);
            }

            private void AddStars(List<DetectedStar>? stars) {
                Parts["StarList"] = Text(stars?.Count ?? -1);
                Stars = stars?.Select(star => string.Join('|',
                    Text(star.HFR),
                    Text(star.FWHM),
                    Text(star.Eccentricity),
                    Text(star.Position.X),
                    Text(star.Position.Y),
                    Text(star.AverageBrightness),
                    Text(star.MaxBrightness),
                    Text(star.Background),
                    Text(star.BoundingBox.X),
                    Text(star.BoundingBox.Y),
                    Text(star.BoundingBox.Width),
                    Text(star.BoundingBox.Height))).ToList();
            }

            private void AddFile(string prefix, string path) {
                var bytes = File.ReadAllBytes(path);
                var fileName = Path.GetFileName(path);
                NeutralizeXisfCreationTime(bytes);
                if (NeutralizeFitsChecksum(bytes) is bool isValid) {
                    Parts[prefix + "fitsChecksumValid"] = isValid.ToString();
                }
                Parts[prefix + "extension"] = fileName[fileName.IndexOf('.')..];
                Parts[prefix + "length"] = Text(bytes.Length);
                Parts[prefix + "sha256"] = Hash<byte>(bytes);
            }

            private static void NeutralizeXisfCreationTime(byte[] bytes) {
                var header = bytes.AsSpan(0, Math.Min(bytes.Length, 64 * 1024));
                var property = header.IndexOf("XISF:CreationTime"u8);
                if (property < 0) {
                    return;
                }

                var element = header[property..];
                element = element[..element.IndexOf("/>"u8)];
                var value = element[(element.IndexOf("value=\""u8) + 7)..];
                ReplaceDigits(value[..value.IndexOf((byte)'"')]);
            }

            /// <summary>
            /// cfitsio dates the comments of CHECKSUM and DATASUM, and the CHECKSUM value covers those comments.
            /// The value is therefore verified instead of compared. It always belongs to the last HDU of the file.
            /// </summary>
            private static bool? NeutralizeFitsChecksum(byte[] bytes) {
                const int blockSize = 2880;
                const int cardSize = 80;
                var checksumCard = bytes.AsSpan().IndexOf("CHECKSUM= '"u8);
                var isFits = bytes.AsSpan().StartsWith("SIMPLE  ="u8);
                if (!isFits || checksumCard < 0 || checksumCard % cardSize != 0) {
                    return null;
                }

                var hdu = checksumCard / blockSize * blockSize;
                while (hdu > 0 && !bytes.AsSpan(hdu).StartsWith("XTENSION="u8)) {
                    hdu -= blockSize;
                }

                ulong sum = 0;
                for (var i = hdu; i < bytes.Length; i += sizeof(uint)) {
                    sum += BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(i));
                }
                while (sum > uint.MaxValue) {
                    sum = (sum & uint.MaxValue) + (sum >> 32);
                }

                bytes.AsSpan(checksumCard + 11, 16).Fill((byte)'0');
                ReplaceDigits(bytes.AsSpan(checksumCard + 30, cardSize - 30));
                var datasumCard = bytes.AsSpan(hdu).IndexOf("DATASUM = '"u8);
                var datasumComment = bytes.AsSpan(hdu + datasumCard, cardSize);
                ReplaceDigits(datasumComment[datasumComment.IndexOf((byte)'/')..]);
                return sum == uint.MaxValue;
            }

            private static void ReplaceDigits(Span<byte> text) {
                foreach (ref var character in text) {
                    if (character is >= (byte)'0' and <= (byte)'9') {
                        character = (byte)'0';
                    }
                }
            }

            private void AddPixels(string name, ushort[]? pixels) {
                Parts[name] = pixels == null ? "null" : Hash<ushort>(pixels);
            }

            private static string Hash<T>(ReadOnlySpan<T> values) where T : unmanaged {
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                for (var offset = 0; offset < values.Length; offset += HashBufferSize) {
                    hash.AppendData(MemoryMarshal.AsBytes(values.Slice(offset, Math.Min(HashBufferSize, values.Length - offset))));
                }
                return Convert.ToHexString(hash.GetHashAndReset());
            }

            private static string Text(IFormattable value) {
                return value.ToString(value is double or float ? "R" : null, CultureInfo.InvariantCulture);
            }
        }
    }
}
