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
using NINA.Core.Utility;
using NINA.Image.ImageData;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Windows.Threading;

namespace NINA.Benchmark.ImagePipeline {

    /// <summary>
    /// Measures and fingerprints the image pipeline through its public API, so that the same source can be compiled
    /// against two versions of the production code and the results compared.
    /// </summary>
    internal static class ImagePipelineProbe {
        public const string Switch = "--image-pipeline";

        private const string Usage = """
            --image-pipeline --corpus <directory> [--images <spec;spec>] [--stages <name,name>] [--output <file.json>]
                             [--work <directory>] [--fingerprint-only [--repeat <n>]] [--no-frame-gc]
                             [--warmup <n>] [--min-iterations <n>] [--max-iterations <n>] [--stage-seconds <s>]
            --image-pipeline --report <result file or directory>
            --image-pipeline --compare <A file or directory> <B file or directory> [--tolerance <relative>]

            Image spec: file name relative to the corpus, optionally followed by modifiers: @RGGB, @mono, @synthetic-RGGB,
            @crop=<width>x<height>[+<left>+<top>] and @tile=<width>x<height>.
            Stage name: a complete name or its leading part, for example "detect" or "detect/high-none".
            Exit codes: 0 identical, 1 star measurements differ within the tolerance, 2 different, 3 failed.
            """;

        public static int Run(string[] args) {
            try {
                CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
                var options = ProbeOptions.Parse(args);
                return options.Command switch {
                    ProbeCommand.Report => ProbeComparison.Report(options.Inputs[0]),
                    ProbeCommand.Compare => ProbeComparison.Compare(options.Inputs[0], options.Inputs[1], options.Tolerance),
                    _ => RunOnDispatcher(options)
                };
            } catch (Exception ex) when (ex is ArgumentException or FormatException) {
                Console.Error.WriteLine(ex.Message);
                Console.Error.WriteLine(Usage);
                return 3;
            } catch (Exception ex) {
                Console.Error.WriteLine(ex);
                return 3;
            }
        }

        /// <summary>
        /// RenderedImage captures the dispatcher of the thread that initializes it and needs it for thumbnails.
        /// </summary>
        private static int RunOnDispatcher(ProbeOptions options) {
            var dispatcher = Dispatcher.CurrentDispatcher;
            RuntimeHelpers.RunClassConstructor(typeof(RenderedImage).TypeHandle);
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));

            var run = RunAsync(options);
            run.ContinueWith(_ => dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal), TaskScheduler.Default);
            Dispatcher.Run();
            return run.GetAwaiter().GetResult();
        }

        private static async Task<int> RunAsync(ProbeOptions options) {
            var started = Stopwatch.GetTimestamp();
            var workDirectory = Path.Combine(options.WorkDirectory, $"probe-{Environment.ProcessId}");
            // Keeps logs and cached files of the probe out of the storage of an installed application.
            CoreUtil.APPLICATIONTEMPPATH = Path.Combine(workDirectory, "nina");
            Logger.SetLogLevel(LogLevelEnum.ERROR);
            if (!options.FingerprintOnly) {
                Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal;
            }

            try {
                var services = new ProbeServices();
                var header = CreateHeader(options);
                PrintHeader(header);

                var results = new List<StageResult>();
                var peakBefore = 0L;
                using var heapListener = new HeapAllocationListener();
                foreach (var spec in GetImageSpecs(options)) {
                    ProbeMeasurement.Settle(releaseMemory: true);
                    ProbeImage image;
                    try {
                        image = await ProbeImage.LoadAsync(services, options.Corpus, spec);
                    } catch (Exception ex) when (ex is not (ArgumentException or FileNotFoundException)) {
                        // How a damaged file fails is observable behavior too.
                        Console.WriteLine($"{spec}: {ex.Message}");
                        results.Add(new StageResult(spec, "load/source", null, null, Fingerprint.Of(ex), true));
                        continue;
                    }

                    Console.WriteLine($"{spec}: {image.Width}x{image.Height}, {image.BitDepth} bit, {image.Pattern}");
                    peakBefore = ProbeMeasurement.GetMemory().PeakPrivateBytes;
                    results.AddRange(await RunImageAsync(services, image, workDirectory, options, heapListener));
                }

                var memory = ProbeMeasurement.GetMemory();
                var totals = new ProcessTotals(
                    memory.PeakWorkingSet,
                    memory.PeakPrivateBytes,
                    peakBefore,
                    GC.GetTotalAllocatedBytes(),
                    new[] { GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2) },
                    Stopwatch.GetElapsedTime(started).TotalSeconds);
                var result = new ProbeResult(header, results, totals);
                if (options.Output != null) {
                    result.Write(options.Output);
                }
                ProbeComparison.PrintReport(new[] { result });
                return 0;
            } finally {
                Logger.CloseAndFlush();
                DeleteWorkDirectory(workDirectory);
            }
        }

        private static async Task<List<StageResult>> RunImageAsync(ProbeServices services, ProbeImage image, string workDirectory, ProbeOptions options, HeapAllocationListener heapListener) {
            IEnumerable<ProbeStage> GetStages() {
                return new ImagePipelineStages(services, image, workDirectory, options.CollectPerFrame).Create().Where(stage => stage.IsSelected(options.Stages));
            }

            var results = new List<StageResult>();
            foreach (var stage in GetStages()) {
                Console.WriteLine($"  {stage.Name}");
                results.Add(options.FingerprintOnly
                    ? await FingerprintAsync(image, stage, options.Repeat)
                    : await MeasureAsync(image, stage, options));
            }

            if (options.FingerprintOnly) {
                return results;
            }

            var windows = new List<(DateTime Start, DateTime End, long Private, long WorkingSet)>();
            heapListener.Start();
            foreach (var stage in GetStages()) {
                windows.Add(await MeasureMemoryAsync(stage));
            }
            heapListener.Stop();

            return results.Zip(windows, (result, window) => {
                var (loh, poh) = heapListener.GetBytes(window.Start, window.End);
                return result with { Memory = new StageMemory(loh, poh, window.Private, window.WorkingSet) };
            }).ToList();
        }

        private static async Task<StageResult> FingerprintAsync(ProbeImage image, ProbeStage stage, int repeat) {
            var fingerprints = new Fingerprint[repeat];
            for (var i = 0; i < fingerprints.Length; i++) {
                ProbeMeasurement.Settle();
                var (_, output) = await ProbeMeasurement.RunAsync(stage, await stage.Prepare());
                fingerprints[i] = Fingerprint.Of(output);
                Discard(output);
            }
            return new StageResult(image.Name, stage.Name, null, null, fingerprints[0], fingerprints.All(fingerprints[0].Matches));
        }

        /// <summary>
        /// The first and the last output are fingerprinted, which reveals results that vary between iterations.
        /// </summary>
        private static async Task<StageResult> MeasureAsync(ProbeImage image, ProbeStage stage, ProbeOptions options) {
            Fingerprint? first = null;
            Fingerprint? last = null;
            object? retained = null;
            var samples = new List<Sample>();
            var budget = TimeSpan.FromSeconds(options.StageSeconds);
            var warmup = options.Warmup;
            var firstMs = 0d;
            var started = 0L;

            for (var i = 0; ; i++) {
                var input = await stage.Prepare();
                if (!stage.IsFrameLoop) {
                    ProbeMeasurement.Settle();
                }

                var (sample, output) = await ProbeMeasurement.RunAsync(stage, input);
                input = null;

                if (i == 0) {
                    firstMs = sample.WallMs;
                    first = Fingerprint.Of(output);
                    // Slow stages spend their time in loops that are already optimized after the first call.
                    warmup = sample.WallMs > 1000 ? 1 : options.Warmup;
                }
                if (i == warmup) {
                    started = Stopwatch.GetTimestamp();
                }
                if (i >= warmup) {
                    samples.Add(sample);
                }

                var enough = samples.Count >= options.MinIterations && Stopwatch.GetElapsedTime(started) >= budget;
                var done = enough || samples.Count >= options.MaxIterations;
                if (done) {
                    last = Fingerprint.Of(output);
                }

                // The application keeps showing the previous frame until the next one is ready.
                retained = stage.IsFrameLoop ? output : null;
                Discard(output);
                output = null;
                if (done) {
                    break;
                }
            }

            GC.KeepAlive(retained);
            var timing = new StageTiming(
                firstMs,
                samples.Select(sample => sample.WallMs).ToArray(),
                samples.Select(sample => sample.CpuMs).ToArray(),
                samples.Select(sample => sample.AllocatedBytes).ToArray(),
                new[] { samples.Sum(sample => sample.Gen0), samples.Sum(sample => sample.Gen1), samples.Sum(sample => sample.Gen2) },
                samples.Sum(sample => sample.GcPauseMs));
            return new StageResult(image.Name, stage.Name, timing, null, first!, first!.Matches(last!));
        }

        private static async Task<(DateTime Start, DateTime End, long Private, long WorkingSet)> MeasureMemoryAsync(ProbeStage stage) {
            var input = await stage.Prepare();
            ProbeMeasurement.Settle(releaseMemory: true);

            // Event timestamps can be off by one system clock tick, so the window gets a quiet margin on both sides.
            await Task.Delay(50);
            var start = DateTime.UtcNow.AddMilliseconds(-25);
            object? output;
            using var sampler = new MemoryPeakSampler();
            (_, output) = await ProbeMeasurement.RunAsync(stage, input);
            sampler.Dispose();
            await Task.Delay(50);
            var end = DateTime.UtcNow.AddMilliseconds(-25);

            Discard(output);
            return (start, end, sampler.PeakPrivateBytes, sampler.PeakWorkingSetBytes);
        }

        public static void Discard(object? output) {
            switch (output) {
                case SavedFile file:
                    File.Delete(file.Path);
                    break;
                case IReadOnlyDictionary<string, object?> composite:
                    foreach (var value in composite.Values) {
                        Discard(value);
                    }
                    break;
            }
        }

        /// <summary>
        /// A failed cfitsio save keeps its file open until the process ends, so cleaning up can be impossible.
        /// </summary>
        private static void DeleteWorkDirectory(string path) {
            try {
                if (Directory.Exists(path)) {
                    Directory.Delete(path, recursive: true);
                }
            } catch (IOException ex) {
                Console.WriteLine($"Not deleted: {path} ({ex.Message})");
            }
        }

        private static IReadOnlyList<string> GetImageSpecs(ProbeOptions options) {
            if (options.Images.Count > 0) {
                return options.Images;
            }
            return Directory
                .EnumerateFiles(options.Corpus, "*", SearchOption.AllDirectories)
                .Where(ProbeImage.IsSupported)
                .Select(path => Path.GetRelativePath(options.Corpus, path).Replace('\\', '/'))
                .Order(StringComparer.Ordinal)
                .ToList();
        }

        private static ProbeHeader CreateHeader(ProbeOptions options) {
            var imageAssembly = typeof(BaseImageData).Assembly;
            var optimizerDisabled = imageAssembly
                .GetCustomAttributes(typeof(DebuggableAttribute), inherit: false)
                .Cast<DebuggableAttribute>()
                .Any(attribute => attribute.IsJITOptimizerDisabled);
            var affinity = (ulong)Process.GetCurrentProcess().ProcessorAffinity;
            var variables = Environment.GetEnvironmentVariables()
                .Cast<DictionaryEntry>()
                .Where(entry => entry.Key.ToString()!.StartsWith("DOTNET_", StringComparison.OrdinalIgnoreCase))
                .OrderBy(entry => entry.Key.ToString(), StringComparer.Ordinal)
                .ToDictionary(entry => entry.Key.ToString()!, entry => entry.Value?.ToString() ?? string.Empty);

            return new ProbeHeader(
                DateTime.UtcNow,
                AppContext.BaseDirectory,
                CoreUtil.Version,
                !optimizerDisabled,
                $"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}",
                Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "unknown",
                $"0x{affinity:X}",
                Environment.ProcessorCount,
                ProbeMeasurement.CountPhysicalCores(affinity),
                Vector<byte>.Count,
                new Dictionary<string, bool> {
                    ["SSE4.2"] = Sse42.IsSupported,
                    ["AVX"] = Avx.IsSupported,
                    ["AVX2"] = Avx2.IsSupported,
                    ["FMA"] = Fma.IsSupported,
                    ["BMI2"] = Bmi2.IsSupported,
                    ["LZCNT"] = Lzcnt.IsSupported,
                    ["AVX512F"] = Avx512F.IsSupported
                },
                GCSettings.IsServerGC,
                GCSettings.LatencyMode.ToString(),
                GC.GetConfigurationVariables().TryGetValue("GCHeapHardLimit", out var limit) ? Convert.ToInt64(limit) : 0,
                variables,
                options.FingerprintOnly);
        }

        private static void PrintHeader(ProbeHeader header) {
            Console.WriteLine($"Build: {header.BuildDirectory} (N.I.N.A. {header.NinaVersion}, {(header.Optimized ? "optimized" : "NOT OPTIMIZED")})");
            Console.WriteLine($"Runtime: {header.Runtime}");
            Console.WriteLine($"CPU: {header.Cpu}; affinity {header.Affinity} = {header.LogicalProcessors} logical processors on {header.PhysicalCores} physical cores");
            Console.WriteLine($"SIMD: Vector<byte>.Count {header.VectorByteCount}; {string.Join(", ", header.InstructionSets.Select(set => $"{set.Key} {(set.Value ? "on" : "off")}"))}");
            Console.WriteLine($"GC: {(header.ServerGc ? "server" : "workstation")}, latency mode {header.GcLatencyMode}, heap hard limit {header.GcHeapHardLimitBytes / 1048576} MB");
            Console.WriteLine($"Variables: {string.Join(", ", header.DotnetVariables.Select(variable => $"{variable.Key}={variable.Value}"))}");
        }

        private enum ProbeCommand {
            Measure,
            Report,
            Compare
        }

        private sealed class ProbeOptions {
            public ProbeCommand Command { get; private set; }
            public List<string> Inputs { get; } = new();
            public double Tolerance { get; private set; } = 1e-6;
            public string Corpus { get; private set; } = string.Empty;
            public List<string> Images { get; private set; } = new();
            public List<string> Stages { get; private set; } = new();
            public string? Output { get; private set; }
            public string WorkDirectory { get; private set; } = Path.GetTempPath();
            public bool FingerprintOnly { get; private set; }
            public int Repeat { get; private set; } = 2;
            public bool CollectPerFrame { get; private set; } = true;
            public int Warmup { get; private set; } = 3;
            public int MinIterations { get; private set; } = 3;
            public int MaxIterations { get; private set; } = 15;
            public double StageSeconds { get; private set; } = 2;

            public static ProbeOptions Parse(string[] args) {
                var options = new ProbeOptions();
                var arguments = new Queue<string>(args);

                string Next(string option) {
                    return arguments.TryDequeue(out var value) ? value : throw new ArgumentException($"{option} needs a value.");
                }

                while (arguments.TryDequeue(out var argument)) {
                    switch (argument) {
                        case "--report":
                            options.Command = ProbeCommand.Report;
                            options.Inputs.Add(Next(argument));
                            break;
                        case "--compare":
                            options.Command = ProbeCommand.Compare;
                            options.Inputs.Add(Next(argument));
                            options.Inputs.Add(Next(argument));
                            break;
                        case "--tolerance":
                            options.Tolerance = double.Parse(Next(argument), CultureInfo.InvariantCulture);
                            break;
                        case "--corpus":
                            options.Corpus = Path.GetFullPath(Next(argument));
                            break;
                        case "--images":
                            options.Images = Split(Next(argument), ';');
                            break;
                        case "--stages":
                            options.Stages = Split(Next(argument), ',');
                            break;
                        case "--output":
                            options.Output = Next(argument);
                            break;
                        case "--work":
                            options.WorkDirectory = Path.GetFullPath(Next(argument));
                            break;
                        case "--fingerprint-only":
                            options.FingerprintOnly = true;
                            break;
                        case "--repeat":
                            options.Repeat = int.Parse(Next(argument), CultureInfo.InvariantCulture);
                            break;
                        case "--no-frame-gc":
                            options.CollectPerFrame = false;
                            break;
                        case "--warmup":
                            options.Warmup = int.Parse(Next(argument), CultureInfo.InvariantCulture);
                            break;
                        case "--min-iterations":
                            options.MinIterations = int.Parse(Next(argument), CultureInfo.InvariantCulture);
                            break;
                        case "--max-iterations":
                            options.MaxIterations = int.Parse(Next(argument), CultureInfo.InvariantCulture);
                            break;
                        case "--stage-seconds":
                            options.StageSeconds = double.Parse(Next(argument), CultureInfo.InvariantCulture);
                            break;
                        default:
                            throw new ArgumentException($"Unknown option: {argument}");
                    }
                }

                if (options.Command == ProbeCommand.Measure && !Directory.Exists(options.Corpus)) {
                    throw new ArgumentException($"Corpus directory not found: {options.Corpus}");
                }
                if (options.MinIterations < 1 || options.MaxIterations < options.MinIterations || options.Warmup < 0 || options.Repeat < 1) {
                    throw new ArgumentException("Iteration limits are inconsistent.");
                }
                return options;
            }

            private static List<string> Split(string value, char separator) {
                return value.Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            }
        }
    }
}
