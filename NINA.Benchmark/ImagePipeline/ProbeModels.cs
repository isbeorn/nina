#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NINA.Benchmark.ImagePipeline {

    internal sealed record ProbeResult(ProbeHeader Header, List<StageResult> Stages, ProcessTotals Totals) {

        private static readonly JsonSerializerOptions Json = new() {
            WriteIndented = true,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public void Write(string path) {
            var fullPath = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, JsonSerializer.Serialize(this, Json));
        }

        public static ProbeResult Read(string path) {
            return JsonSerializer.Deserialize<ProbeResult>(File.ReadAllText(path), Json)
                ?? throw new InvalidDataException($"Empty probe result: {path}");
        }
    }

    internal sealed record ProbeHeader(
        DateTime CreatedUtc,
        string BuildDirectory,
        string NinaVersion,
        bool Optimized,
        string Runtime,
        string Cpu,
        string Affinity,
        int LogicalProcessors,
        int PhysicalCores,
        int VectorByteCount,
        Dictionary<string, bool> InstructionSets,
        bool ServerGc,
        string GcLatencyMode,
        long GcHeapHardLimitBytes,
        Dictionary<string, string> DotnetVariables,
        bool FingerprintOnly);

    internal sealed record StageResult(
        string Image,
        string Stage,
        StageTiming? Timing,
        StageMemory? Memory,
        Fingerprint Fingerprint,
        bool Deterministic);

    /// <summary>
    /// Wall, CPU and allocation values are per iteration. Medians are derived from the samples when reporting.
    /// </summary>
    internal sealed record StageTiming(
        double FirstMs,
        double[] WallMs,
        double[] CpuMs,
        long[] AllocatedBytes,
        int[] GcCounts,
        double GcPauseMs);

    /// <summary>
    /// Taken from one separate, untimed iteration. Peaks are increases over the settled process state.
    /// </summary>
    internal sealed record StageMemory(
        long LohBytes,
        long PohBytes,
        long PeakPrivateBytes,
        long PeakWorkingSetBytes);

    internal sealed record ProcessTotals(
        long PeakWorkingSetBytes,
        long PeakPrivateBytes,
        long PeakPrivateBytesBeforeStages,
        long AllocatedBytes,
        int[] GcCounts,
        double ElapsedSeconds);
}
