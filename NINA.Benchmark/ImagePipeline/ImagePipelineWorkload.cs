#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using BenchmarkDotNet.Jobs;
using NINA.Image.ImageData;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Runtime.Intrinsics.X86;
using System.Security.Cryptography;

namespace NINA.Benchmark.ImagePipeline {

    /// <summary>
    /// The combinations of frames and stages. All settings come from environment variables, because BenchmarkDotNet creates
    /// the configuration without arguments and passes the variables on to the measured processes.
    /// </summary>
    internal static class ImagePipelineWorkload {
        public const string CorpusVariable = "NINA_BENCHMARK_CORPUS";
        public const string FramesVariable = "NINA_BENCHMARK_FRAMES";
        public const string StagesVariable = "NINA_BENCHMARK_STAGES";
        public const string CompleteFrame = "end-to-end/frame";

        private const string Mono = "mono_6224x4168_lowers_ha_01.fits";
        private const string Color = "osc_rggb_4144x2822_asi294mc_01.fits";
        private const string Dark = "mono_6224x4168_dark_180s_01.fits";
        private const string Debayer = "render/debayer-stretch";
        private const string Detection = "detect/high-none";

        private static readonly string[] SelectedFrames = BenchmarkVariable.GetList(FramesVariable);
        private static readonly string[] SelectedStages = BenchmarkVariable.GetList(StagesVariable);

        public static string Corpus => Environment.GetEnvironmentVariable(CorpusVariable) ?? string.Empty;

        public static IReadOnlyList<string> Frames => SelectedFrames.Length > 0 ? SelectedFrames : [Mono, Color, Dark];

        public static IReadOnlyList<string> Stages => SelectedStages.Length > 0
            ? SelectedStages
            : ["statistics/create", "render/stretch", Debayer, Detection, "save-fits/legacy", "save-xisf/none", "save-xisf/lz4-shuffle", "load/xisf"];

        /// <summary>
        /// Without a selection, the stages that do not depend on the kind of the frame only run for one frame.
        /// </summary>
        public static bool IsSelected(string frame, string stage) {
            if (stage == CompleteFrame || SelectedFrames.Length > 0 || SelectedStages.Length > 0) {
                return true;
            }

            return frame switch {
                Mono => stage != Debayer,
                Color => stage is Debayer or Detection,
                _ => false
            };
        }

        /// <summary>
        /// Builds before the faster star detection need several seconds for frames that only consist of noise.
        /// </summary>
        public static bool IsSlowBefore(string frame, string stage) {
            var isNoise = new[] { "bias", "dark", "flat" }.Any(kind => frame.Contains(kind, StringComparison.OrdinalIgnoreCase));
            return isNoise && (stage == CompleteFrame || stage.StartsWith("detect", StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// A published build whose NINA assemblies get measured. Without a directory it is the current source.
    /// </summary>
    internal sealed record BenchmarkBuild(string Name, string? Directory) {
        public const string BaselineVariable = "NINA_BENCHMARK_BASELINE";
        public const string CurrentVariable = "NINA_BENCHMARK_CURRENT";

        public static IReadOnlyList<BenchmarkBuild> All { get; } = CreateAll();

        public static bool LacksCurrent => All is [{ IsBaseline: true }];

        public bool IsBaseline => Name == "Baseline";

        public string ImageAssembly => Path.Combine(Directory ?? string.Empty, "NINA.Image.dll");

        /// <summary>
        /// The hash identifies the measured code in every table.
        /// </summary>
        public string Label => File.Exists(ImageAssembly) ? $"{Name} {GetHash(ImageAssembly)[..8]}" : Name;

        public Argument[] CreateArguments() {
            string[] arguments = [
                "/p:UseSharedCompilation=false",
                "/p:GeneratePackageOnBuild=false",
                "/p:RunPostBuildEvent=Never",
                .. Directory == null ? Array.Empty<string>() : [$"/p:NinaBuildDirectory={Directory}"]
            ];
            return arguments.Select(argument => new MsBuildArgument(argument)).ToArray();
        }

        public static string GetHash(string path) {
            return Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
        }

        private static List<BenchmarkBuild> CreateAll() {
            var baseline = BenchmarkVariable.GetDirectory(BaselineVariable);
            var current = BenchmarkVariable.GetDirectory(CurrentVariable);
            var builds = new List<BenchmarkBuild>();

            if (baseline != null) {
                builds.Add(new BenchmarkBuild("Baseline", baseline));
            }

            if (current != null || baseline == null) {
                builds.Add(new BenchmarkBuild("Current", current));
            }

            return builds;
        }
    }

    /// <summary>
    /// The processors of a measured process. LowPower approximates an Intel J4005 with two physical cores and no AVX.
    /// </summary>
    internal sealed record ProcessorSetup(string Name, long Affinity, bool UseAvx) {
        public const string SetupsVariable = "NINA_BENCHMARK_SETUPS";

        public static IReadOnlyList<ProcessorSetup> Selected { get; } = CreateSelected();

        public EnvironmentVariable[] CreateVariables(BenchmarkBuild build) {
            var variables = new List<EnvironmentVariable> {
                new(BenchmarkProcess.AffinityVariable, Affinity.ToString("X", CultureInfo.InvariantCulture))
            };

            if (!UseAvx) {
                variables.Add(new EnvironmentVariable("DOTNET_EnableAVX", "0"));
            }

            if (build.Directory != null) {
                variables.Add(new EnvironmentVariable(BenchmarkProcess.BuildVariable, build.Directory));
            }

            return variables.ToArray();
        }

        private static ProcessorSetup[] CreateSelected() {
            var available = (ulong)Process.GetCurrentProcess().ProcessorAffinity;
            var logical = BitOperations.PopCount(available);
            var cores = ProbeMeasurement.CountPhysicalCores(available);
            var threadsPerCore = Math.Max(1, logical / Math.Max(1, cores));

            // The first cores handle most interrupts, so only small machines use them.
            var firstCore = (cores >= 4 ? 2 : 0) * threadsPerCore;
            var firstProcessor = logical >= 16 ? 8 : 0;
            ProcessorSetup[] setups = [
                new("LowPower", (1L << firstCore) | (1L << (firstCore + threadsPerCore)), UseAvx: false),
                new("Normal", ((1L << Math.Min(8, logical)) - 1) << firstProcessor, UseAvx: true)
            ];

            var selected = BenchmarkVariable.GetList(SetupsVariable);
            return setups.Where(setup => selected.Length == 0 || selected.Contains(setup.Name)).ToArray();
        }
    }

    /// <summary>
    /// Runs in the measured process and stops it when it does not have the intended code or processors.
    /// </summary>
    internal static class BenchmarkProcess {
        public const string AffinityVariable = "NINA_BENCHMARK_EXPECTED_AFFINITY";
        public const string BuildVariable = "NINA_BENCHMARK_EXPECTED_BUILD";

        public static void Verify() {
            VerifyProcessors();
            VerifyAssemblies();
        }

        /// <summary>
        /// BenchmarkDotNet sets the affinity after it has started the process, but the runtime counts the processors only once.
        /// </summary>
        private static void VerifyProcessors() {
            var affinity = (long)Process.GetCurrentProcess().ProcessorAffinity;
            var expected = Convert.ToInt64(Environment.GetEnvironmentVariable(AffinityVariable), 16);
            var expectsAvx = Environment.GetEnvironmentVariable("DOTNET_EnableAVX") != "0" && Vector.IsHardwareAccelerated;
            Console.WriteLine($"// Processors: affinity 0x{affinity:X}, {Environment.ProcessorCount} logical processors, AVX {(Avx.IsSupported ? "on" : "off")}, {Vector<byte>.Count} byte vectors");

            if (affinity != expected || Environment.ProcessorCount != BitOperations.PopCount((ulong)expected)) {
                throw new InvalidOperationException($"The process should use the processors 0x{expected:X}.");
            }

            if (!expectsAvx && Avx.IsSupported) {
                throw new InvalidOperationException("AVX should be off.");
            }
        }

        private static void VerifyAssemblies() {
            var loaded = typeof(BaseImageData).Assembly.Location;
            Console.WriteLine($"// Measured code: {loaded}, SHA-256 {BenchmarkBuild.GetHash(loaded)}");

            var build = Environment.GetEnvironmentVariable(BuildVariable);
            if (string.IsNullOrEmpty(build)) {
                return;
            }

            var assemblies = Directory.GetFiles(build, "*.dll")
                .Where(path => Path.GetFileName(path) is var name && (name.StartsWith("NINA.", StringComparison.Ordinal) || name.StartsWith("Accord", StringComparison.Ordinal)))
                .Where(path => Path.GetFileName(path) != "NINA.Benchmark.dll");
            foreach (var assembly in assemblies) {
                var used = Path.Combine(Path.GetDirectoryName(loaded)!, Path.GetFileName(assembly));
                if (!File.Exists(used) || BenchmarkBuild.GetHash(used) != BenchmarkBuild.GetHash(assembly)) {
                    throw new InvalidOperationException($"{used} is not the file of the measured build {build}.");
                }
            }
        }
    }

    internal static class BenchmarkVariable {

        public static string[] GetList(string name) {
            return (Environment.GetEnvironmentVariable(name) ?? string.Empty)
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        public static string? GetDirectory(string name) {
            var value = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrWhiteSpace(value) ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
        }
    }
}
