#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System.Globalization;
using System.IO;
using System.Text;

namespace NINA.Benchmark.ImagePipeline {

    /// <summary>
    /// Merges result files, prints the measurements and compares fingerprints.
    /// </summary>
    internal static class ProbeComparison {
        private const double Megabyte = 1024 * 1024;
        private const int StarFieldX = 3;
        private const int StarFieldY = 4;
        private const int FirstBoxField = 8;

        private enum Verdict {
            Identical,
            StarRounding,
            Different
        }

        public static int Report(string path) {
            PrintReport(Read(path));
            return 0;
        }

        public static void PrintReport(IReadOnlyCollection<ProbeResult> results) {
            foreach (var image in Merge(results).GroupBy(stage => stage.Image)) {
                Console.WriteLine();
                Console.WriteLine($"## {image.Key}");
                if (image.All(stage => stage.Iterations == 0)) {
                    Console.WriteLine($"{image.Count()} stages fingerprinted, not repeatable: {string.Join(", ", image.Where(stage => !stage.Deterministic).Select(stage => stage.Stage).DefaultIfEmpty("none"))}");
                    continue;
                }

                var table = new Table("stage", "median ms", "min ms", "spread %", "cpu ms", "alloc MB", "LOH MB", "+private MB", "+working set MB", "GC 0/1/2", "GC ms", "first ms", "n", "repeatable");
                foreach (var stage in image.OrderByDescending(stage => stage.MedianMs)) {
                    table.Add(
                        stage.Stage,
                        Number(stage.MedianMs),
                        Number(stage.MinMs),
                        Number(stage.SpreadPercent),
                        Number(stage.CpuMs),
                        Number(stage.AllocatedMegabytes),
                        Number(stage.LohMegabytes),
                        Number(stage.PeakPrivateMegabytes),
                        Number(stage.PeakWorkingSetMegabytes),
                        stage.GcCounts,
                        Number(stage.GcPauseMs),
                        Number(stage.FirstMs),
                        stage.Iterations.ToString(CultureInfo.InvariantCulture),
                        stage.Deterministic ? "yes" : "NO");
                }
                table.Print();
            }

            foreach (var result in results.Where(result => result.Stages.Any(stage => stage.Timing != null && stage.Stage.StartsWith("end-to-end/", StringComparison.Ordinal)))) {
                Console.WriteLine();
                Console.WriteLine(DescribeTotals(result));
            }
        }

        public static int Compare(string pathA, string pathB, double tolerance) {
            var resultsA = Read(pathA);
            var resultsB = Read(pathB);
            Console.WriteLine($"A: {string.Join(", ", resultsA.Select(result => result.Header.BuildDirectory).Distinct())}");
            Console.WriteLine($"B: {string.Join(", ", resultsB.Select(result => result.Header.BuildDirectory).Distinct())}");
            WarnAboutEnvironment(resultsA, resultsB);

            var stagesA = Merge(resultsA);
            var stagesB = Merge(resultsB).ToDictionary(stage => (stage.Image, stage.Stage));
            PrintTimings(stagesA, stagesB);
            PrintTotals(resultsA, resultsB);
            return CompareFingerprints(resultsA, resultsB, tolerance);
        }

        private static List<ProbeResult> Read(string path) {
            var files = Directory.Exists(path)
                ? Directory.EnumerateFiles(path, "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList()
                : new List<string> { path };
            if (files.Count == 0) {
                throw new ArgumentException($"No result files in {path}");
            }
            return files.Select(ProbeResult.Read).ToList();
        }

        private static List<MergedStage> Merge(IEnumerable<ProbeResult> results) {
            return results
                .SelectMany(result => result.Stages)
                .GroupBy(stage => (stage.Image, stage.Stage))
                .Select(group => new MergedStage(group.ToList()))
                .ToList();
        }

        private static void WarnAboutEnvironment(IEnumerable<ProbeResult> resultsA, IEnumerable<ProbeResult> resultsB) {
            var environments = resultsA
                .Concat(resultsB)
                .Select(result => result.Header)
                .Select(header => $"{header.Runtime}; affinity {header.Affinity}; Vector<byte> {header.VectorByteCount}; server GC {header.ServerGc}; heap limit {header.GcHeapHardLimitBytes}; optimized {header.Optimized}")
                .Distinct()
                .ToList();
            foreach (var environment in environments) {
                Console.WriteLine($"{(environments.Count > 1 ? "WARNING, mixed environments: " : "Environment: ")}{environment}");
            }
        }

        private static void PrintTimings(List<MergedStage> stagesA, Dictionary<(string Image, string Stage), MergedStage> stagesB) {
            foreach (var image in stagesA.Where(stage => stage.Iterations > 0).GroupBy(stage => stage.Image)) {
                Console.WriteLine();
                Console.WriteLine($"## {image.Key}");
                var table = new Table("stage", "A ms", "B ms", "B/A", "min B/A", "cpu B/A", "A spread %", "B spread %", "A alloc MB", "B alloc MB", "A LOH MB", "B LOH MB", "A +private MB", "B +private MB");
                foreach (var a in image) {
                    if (!stagesB.TryGetValue((a.Image, a.Stage), out var b) || b.Iterations == 0) {
                        continue;
                    }
                    table.Add(
                        a.Stage,
                        Number(a.MedianMs),
                        Number(b.MedianMs),
                        MergedStage.CompareRounds(a, b),
                        Ratio(b.MinMs, a.MinMs),
                        Ratio(b.CpuMs, a.CpuMs),
                        Number(a.SpreadPercent),
                        Number(b.SpreadPercent),
                        Number(a.AllocatedMegabytes),
                        Number(b.AllocatedMegabytes),
                        Number(a.LohMegabytes),
                        Number(b.LohMegabytes),
                        Number(a.PeakPrivateMegabytes),
                        Number(b.PeakPrivateMegabytes));
                }
                table.Print();
            }
        }

        private static void PrintTotals(List<ProbeResult> resultsA, List<ProbeResult> resultsB) {
            foreach (var (label, results) in new[] { ("A", resultsA), ("B", resultsB) }) {
                foreach (var result in results.Where(result => result.Stages.Count == 1 && result.Stages[0].Timing != null && result.Stages[0].Stage.StartsWith("end-to-end/", StringComparison.Ordinal))) {
                    Console.WriteLine($"{label}: {DescribeTotals(result)}");
                }
            }
        }

        private static string DescribeTotals(ProbeResult result) {
            var totals = result.Totals;
            return $"{result.Stages[0].Image}: process peak working set {Number(totals.PeakWorkingSetBytes / Megabyte)} MB, "
                + $"peak private {Number(totals.PeakPrivateBytes / Megabyte)} MB (loading the input alone: {Number(totals.PeakPrivateBytesBeforeStages / Megabyte)} MB), "
                + $"allocated {Number(totals.AllocatedBytes / Megabyte)} MB, GC {string.Join('/', totals.GcCounts)}";
        }

        private static int CompareFingerprints(List<ProbeResult> resultsA, List<ProbeResult> resultsB, double tolerance) {
            var a = Index(resultsA);
            var b = Index(resultsB);
            var worst = Verdict.Identical;
            var counts = new Dictionary<Verdict, int> { [Verdict.Identical] = 0, [Verdict.StarRounding] = 0, [Verdict.Different] = 0 };

            Console.WriteLine();
            Console.WriteLine("Fingerprints:");
            var common = a.Keys.Intersect(b.Keys).Order().ToList();
            if (common.Count == 0) {
                throw new ArgumentException("The results have no image and stage in common.");
            }

            foreach (var key in common) {
                var name = $"{key.Image} | {key.Stage}";
                var variantsA = a[key];
                var variantsB = b[key];
                if (variantsA.Any(stage => !stage.Deterministic) || variantsB.Any(stage => !stage.Deterministic)) {
                    Console.WriteLine($"  NOT REPEATABLE within one process: {name}");
                }

                // All rounds of one build have to agree as well, so every variant is compared with the first one of A.
                var details = new List<string>();
                var verdict = Verdict.Identical;
                foreach (var other in variantsA.Skip(1).Concat(variantsB)) {
                    if (other.Fingerprint.Matches(variantsA[0].Fingerprint)) {
                        continue;
                    }
                    var otherVerdict = Compare(variantsA[0].Fingerprint, other.Fingerprint, tolerance, details);
                    verdict = otherVerdict > verdict ? otherVerdict : verdict;
                }

                counts[verdict]++;
                worst = verdict > worst ? verdict : worst;
                if (verdict != Verdict.Identical) {
                    Console.WriteLine($"  {(verdict == Verdict.StarRounding ? "STAR ROUNDING" : "DIFFERENT")}: {name}");
                    foreach (var detail in details.Distinct()) {
                        Console.WriteLine($"      {detail}");
                    }
                }
            }

            Console.WriteLine($"  {counts[Verdict.Identical]} identical, {counts[Verdict.StarRounding]} with star rounding up to {tolerance.ToString(CultureInfo.InvariantCulture)} relative, {counts[Verdict.Different]} different");
            if (a.Count > common.Count || b.Count > common.Count) {
                Console.WriteLine($"  Not compared: {a.Count - common.Count} only in A, {b.Count - common.Count} only in B");
            }
            return (int)worst;
        }

        private static Dictionary<(string Image, string Stage), List<StageResult>> Index(IEnumerable<ProbeResult> results) {
            return results
                .SelectMany(result => result.Stages)
                .GroupBy(stage => (stage.Image, stage.Stage))
                .ToDictionary(group => group.Key, group => group.ToList());
        }

        private static Verdict Compare(Fingerprint a, Fingerprint b, double tolerance, List<string> details) {
            var verdict = Verdict.Identical;
            foreach (var part in a.Parts.Keys.Union(b.Parts.Keys)) {
                var valueA = a.Parts.GetValueOrDefault(part, "missing");
                var valueB = b.Parts.GetValueOrDefault(part, "missing");
                if (valueA == valueB) {
                    continue;
                }

                var partVerdict = Verdict.Different;
                if (part.StartsWith(Fingerprint.StarPrefix, StringComparison.Ordinal) && TryGetDeviation(valueA, valueB, out var deviation) && deviation <= tolerance) {
                    partVerdict = Verdict.StarRounding;
                }
                verdict = partVerdict > verdict ? partVerdict : verdict;
                details.Add($"{part}: {Shorten(valueA)} -> {Shorten(valueB)}");
            }

            var starVerdict = CompareStars(a.Stars ?? new List<string>(), b.Stars ?? new List<string>(), tolerance, details);
            return starVerdict > verdict ? starVerdict : verdict;
        }

        private static Verdict CompareStars(List<string> a, List<string> b, double tolerance, List<string> details) {
            if (a.SequenceEqual(b)) {
                return Verdict.Identical;
            }

            var starsA = a.Select(ParseNumbers).ToList();
            var starsB = b.Select(ParseNumbers).ToList();
            var pairs = MatchStars(starsA, starsB);
            var verdict = Verdict.StarRounding;
            if (pairs.Count != a.Count || pairs.Count != b.Count) {
                details.Add($"stars: {a.Count} in A, {b.Count} in B, {pairs.Count} matched by bounding box or position, {a.Count - pairs.Count} only in A, {b.Count - pairs.Count} only in B");
                verdict = Verdict.Different;
            }
            if (pairs.Any(pair => pair.A != pair.B)) {
                details.Add("stars: order differs");
                verdict = Verdict.Different;
            }

            for (var field = 0; field < Fingerprint.StarFields.Length; field++) {
                var deviations = pairs
                    .Select(pair => (A: starsA[pair.A][field], B: starsB[pair.B][field]))
                    .Where(values => !values.A.Equals(values.B))
                    .Select(values => (Absolute: Math.Abs(values.A - values.B), Relative: RelativeDeviation(values.A, values.B)))
                    .ToList();
                if (deviations.Count == 0) {
                    continue;
                }

                var maxRelative = deviations.Max(deviation => deviation.Relative);
                details.Add(string.Create(CultureInfo.InvariantCulture,
                    $"stars.{Fingerprint.StarFields[field]}: {deviations.Count} of {pairs.Count} differ, max absolute {deviations.Max(deviation => deviation.Absolute):G4}, max relative {maxRelative:G4}"));
                if (field >= FirstBoxField || !(maxRelative <= tolerance)) {
                    verdict = Verdict.Different;
                }
            }
            return verdict;
        }

        private static List<(int A, int B)> MatchStars(List<double[]> a, List<double[]> b) {
            const double maxDistance = 2;
            var pairs = new List<(int A, int B)>();
            var free = Enumerable.Range(0, b.Count).ToHashSet();
            var boxes = Enumerable.Range(0, b.Count).ToLookup(index => string.Join('|', b[index][FirstBoxField..]));
            var unmatched = new List<int>();

            for (var i = 0; i < a.Count; i++) {
                var candidates = boxes[string.Join('|', a[i][FirstBoxField..])].Where(free.Contains).ToList();
                if (candidates.Count == 0) {
                    unmatched.Add(i);
                    continue;
                }
                var match = candidates.Contains(i) ? i : candidates[0];
                free.Remove(match);
                pairs.Add((i, match));
            }

            foreach (var i in unmatched) {
                var nearest = free
                    .Select(index => (Index: index, Distance: Math.Sqrt(Math.Pow(a[i][StarFieldX] - b[index][StarFieldX], 2) + Math.Pow(a[i][StarFieldY] - b[index][StarFieldY], 2))))
                    .Where(candidate => candidate.Distance <= maxDistance)
                    .OrderBy(candidate => candidate.Distance)
                    .ToList();
                if (nearest.Count > 0) {
                    free.Remove(nearest[0].Index);
                    pairs.Add((i, nearest[0].Index));
                }
            }
            return pairs;
        }

        private static bool TryGetDeviation(string a, string b, out double deviation) {
            deviation = double.PositiveInfinity;
            if (a == "null" || b == "null") {
                return false;
            }

            var valuesA = ParseNumbers(a);
            var valuesB = ParseNumbers(b);
            if (valuesA.Length != valuesB.Length) {
                return false;
            }
            deviation = valuesA.Zip(valuesB, RelativeDeviation).DefaultIfEmpty(0).Max();
            return true;
        }

        private static double[] ParseNumbers(string text) {
            return text
                .Split(new[] { '|', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(value => double.Parse(value, CultureInfo.InvariantCulture))
                .ToArray();
        }

        private static double RelativeDeviation(double a, double b) {
            if (a.Equals(b)) {
                return 0;
            }
            // NaN on one side only and infinities are never a rounding difference.
            var deviation = Math.Abs(a - b) / Math.Max(Math.Abs(a), Math.Abs(b));
            return double.IsNaN(deviation) ? double.PositiveInfinity : deviation;
        }

        private static string Shorten(string value) {
            return value.Length <= 48 ? value : value[..45] + "...";
        }

        private static string Number(double value) {
            if (double.IsNaN(value)) {
                return "-";
            }
            return value.ToString(Math.Abs(value) >= 100 ? "F0" : Math.Abs(value) >= 1 ? "F1" : "F2", CultureInfo.InvariantCulture);
        }

        private static string Ratio(double value, double reference) {
            return reference > 0 ? (value / reference).ToString("F2", CultureInfo.InvariantCulture) : "-";
        }

        /// <summary>
        /// One stage from every round of a build. Process-to-process variation exceeds the variation within a process,
        /// so the rounds are summarized separately and weighted equally.
        /// </summary>
        private sealed class MergedStage {
            private readonly double[] wall;
            private readonly double[] roundMedians;
            private readonly List<StageTiming> timings;
            private readonly List<StageMemory> memories;

            public MergedStage(List<StageResult> results) {
                Image = results[0].Image;
                Stage = results[0].Stage;
                Deterministic = results.All(result => result.Deterministic);
                timings = results.Where(result => result.Timing != null).Select(result => result.Timing!).ToList();
                memories = results.Where(result => result.Memory != null).Select(result => result.Memory!).ToList();
                wall = timings.SelectMany(timing => timing.WallMs).Order().ToArray();
                roundMedians = timings.Select(timing => Median(timing.WallMs)).ToArray();
            }

            public string Image { get; }

            public string Stage { get; }

            public bool Deterministic { get; }

            public int Iterations => wall.Length;

            public double MedianMs => Median(roundMedians);

            public double MinMs => Percentile(wall, 0);

            /// <summary>
            /// Range of the round medians, or the interquartile range of the samples if there is only one round.
            /// </summary>
            public double SpreadPercent => (roundMedians.Length > 1 ? roundMedians.Max() - roundMedians.Min() : Percentile(wall, 0.75) - Percentile(wall, 0.25)) / MedianMs * 100;

            public double CpuMs => Median(timings.Select(timing => Median(timing.CpuMs)));

            public double AllocatedMegabytes => Median(timings.Select(timing => Median(timing.AllocatedBytes.Select(bytes => (double)bytes)))) / Megabyte;

            public double FirstMs => Median(timings.Select(timing => timing.FirstMs));

            public double GcPauseMs => Iterations == 0 ? double.NaN : timings.Sum(timing => timing.GcPauseMs) / Iterations;

            public double LohMegabytes => Median(memories.Select(memory => memory.LohBytes / Megabyte));

            public double PeakPrivateMegabytes => Median(memories.Select(memory => memory.PeakPrivateBytes / Megabyte));

            public double PeakWorkingSetMegabytes => Median(memories.Select(memory => memory.PeakWorkingSetBytes / Megabyte));

            public string GcCounts => Iterations == 0
                ? "-"
                : string.Join('/', Enumerable.Range(0, 3).Select(generation => Number((double)timings.Sum(timing => timing.GcCounts[generation]) / Iterations)));

            /// <summary>
            /// Rounds alternate between the builds, so the ratio of each pair cancels slow drifts of the machine.
            /// </summary>
            public static string CompareRounds(MergedStage a, MergedStage b) {
                return a.roundMedians.Length == b.roundMedians.Length
                    ? Ratio(Median(b.roundMedians.Zip(a.roundMedians, (valueB, valueA) => valueB / valueA)), 1)
                    : Ratio(b.MedianMs, a.MedianMs);
            }

            private static double Median(IEnumerable<double> values) {
                return Percentile(values.Order().ToArray(), 0.5);
            }

            private static double Percentile(double[] sorted, double fraction) {
                if (sorted.Length == 0) {
                    return double.NaN;
                }
                var position = (sorted.Length - 1) * fraction;
                var lower = (int)Math.Floor(position);
                var upper = (int)Math.Ceiling(position);
                return sorted[lower] + ((sorted[upper] - sorted[lower]) * (position - lower));
            }
        }

        /// <summary>
        /// A Markdown table with aligned columns.
        /// </summary>
        private sealed class Table {
            private readonly List<string[]> rows = new();

            public Table(params string[] headers) {
                rows.Add(headers);
            }

            public void Add(params string[] cells) {
                rows.Add(cells);
            }

            public void Print() {
                var widths = Enumerable.Range(0, rows[0].Length).Select(column => rows.Max(row => row[column].Length)).ToArray();
                Console.WriteLine(Format(rows[0], widths));
                Console.WriteLine(Format(widths.Select((width, column) => column == 0 ? new string('-', width) : new string('-', width - 1) + ":").ToArray(), widths));
                foreach (var row in rows.Skip(1)) {
                    Console.WriteLine(Format(row, widths));
                }
            }

            private static string Format(string[] cells, int[] widths) {
                var line = new StringBuilder("|");
                for (var column = 0; column < cells.Length; column++) {
                    line.Append(' ').Append(column == 0 ? cells[column].PadRight(widths[column]) : cells[column].PadLeft(widths[column])).Append(" |");
                }
                return line.ToString();
            }
        }
    }
}
