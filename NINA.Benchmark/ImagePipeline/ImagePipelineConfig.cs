#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Filters;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Order;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Validators;
using Perfolizer.Horology;
using Perfolizer.Mathematics.Common;
using Perfolizer.Metrology;
using System.Collections.Immutable;
using System.IO;

namespace NINA.Benchmark.ImagePipeline {

    /// <summary>
    /// Frames with little spread between the calls, because the application collects the garbage of a frame itself.
    /// </summary>
    public sealed class ImagePipelineFrameConfig : ImagePipelineConfig {

        public ImagePipelineFrameConfig() : base(launchCount: 3, collectBetweenCalls: false) {
        }
    }

    public sealed class ImagePipelineStageConfig : ImagePipelineConfig {

        public ImagePipelineStageConfig() : base(launchCount: 2, collectBetweenCalls: true) {
        }
    }

    /// <summary>
    /// One job for each build and processor setup. The baseline build is the baseline of its setup, so both share one table.
    /// </summary>
    public abstract class ImagePipelineConfig : ManualConfig {

        protected ImagePipelineConfig(int launchCount, bool collectBetweenCalls) {
            foreach (var setup in ProcessorSetup.Selected) {
                foreach (var build in BenchmarkBuild.All) {
                    AddJob(CreateJob(build, setup, launchCount, collectBetweenCalls, isShort: false));

                    if (build.IsBaseline) {
                        AddJob(CreateJob(build, setup, launchCount, collectBetweenCalls, isShort: true));
                    }
                }
            }

            // Without published builds, BenchmarkDotNet compiles the libraries of NINA as well.
            WithBuildTimeout(TimeSpan.FromMinutes(10));
            AddFilter(new SimpleFilter(IsMeasured));
            AddValidator(new SettingsValidator());
            AddColumn(new JobColumn("Setup", job => job.Setup), new JobColumn("Build", job => job.Build.Label));
            AddColumn(StatisticColumn.Median);
            AddExporter(JsonExporter.Full);
            HideColumns("Method", "Job", "Arguments", "EnvironmentVariables", "Affinity", "LaunchCount", "IterationCount", "MaxIterationCount",
                "MinIterationCount", "MaxWarmupIterationCount", "MinWarmupIterationCount", "WarmupCount");
            WithOrderer(new BuildComparisonOrderer());
            WithSummaryStyle(SummaryStyle.Default
                .WithTimeUnit(TimeUnit.Millisecond)
                .WithSizeUnit(SizeUnit.MB)
                .WithMaxParameterColumnWidth(60));

            if (BenchmarkBuild.All.Any(build => build.IsBaseline)) {
                AddColumn(StatisticalTestColumn.Create("5%"));
            }
        }

        /// <summary>
        /// A call lasts at least a few milliseconds, so every iteration is a single call and can get its own input.
        /// </summary>
        private static Job CreateJob(BenchmarkBuild build, ProcessorSetup setup, int launchCount, bool collectBetweenCalls, bool isShort) {
            var job = Job.Default
                .WithId(new JobName(build.Name, setup.Name, isShort).ToString())
                .WithAffinity((IntPtr)setup.Affinity)
                .WithEnvironmentVariables(setup.CreateVariables(build))
                .WithArguments(build.CreateArguments())
                .WithPowerPlan(PowerPlan.UserPowerPlan)
                .WithGcForce(collectBetweenCalls)
                .WithEvaluateOverhead(false)
                .WithInvocationCount(1)
                .WithUnrollFactor(1);

            // The runtime replaces code of the pipeline with faster versions during roughly the first ten calls.
            job = isShort
                ? job.WithLaunchCount(Math.Min(2, launchCount)).WithWarmupCount(1).WithIterationCount(3)
                : job.WithLaunchCount(launchCount).WithMinWarmupCount(12).WithMaxWarmupCount(20).WithMinIterationCount(10).WithMaxIterationCount(20);

            return build.IsBaseline ? job.AsBaseline() : job;
        }

        /// <summary>
        /// The short job replaces the regular one of the baseline where a single call takes seconds.
        /// </summary>
        private static bool IsMeasured(BenchmarkCase benchmark) {
            var frame = (string)benchmark.Parameters["Frame"];
            var stage = (string?)benchmark.Parameters["Stage"] ?? ImagePipelineWorkload.CompleteFrame;
            var job = JobName.Parse(benchmark.Job);
            var isShort = job.Build.IsBaseline && ImagePipelineWorkload.IsSlowBefore(frame, stage);

            return ImagePipelineWorkload.IsSelected(frame, stage) && job.IsShort == isShort;
        }

        private sealed class SettingsValidator : IValidator {
            public bool TreatsWarningsAsErrors => true;

            public IEnumerable<ValidationError> Validate(ValidationParameters validationParameters) {
                if (!Directory.Exists(ImagePipelineWorkload.Corpus)) {
                    yield return new ValidationError(true, $"{ImagePipelineWorkload.CorpusVariable} has to name the directory with the camera frames.");
                }

                if (BenchmarkBuild.LacksCurrent) {
                    yield return new ValidationError(true, $"{BenchmarkBuild.BaselineVariable} also needs {BenchmarkBuild.CurrentVariable}.");
                }

                foreach (var build in BenchmarkBuild.All.Where(build => build.Directory != null && !File.Exists(build.ImageAssembly))) {
                    yield return new ValidationError(true, $"The {build.Name} build does not exist: {build.ImageAssembly}");
                }
            }
        }

        private sealed class JobColumn(string name, Func<(string Setup, BenchmarkBuild Build), string> getValue) : IColumn {
            public string Id => $"{nameof(ImagePipelineConfig)}.{name}";

            public string ColumnName => name;

            public bool AlwaysShow => true;

            public ColumnCategory Category => ColumnCategory.Job;

            public int PriorityInCategory => 0;

            public bool IsNumeric => false;

            public UnitType UnitType => UnitType.Dimensionless;

            public string Legend => name == "Build" ? "Build and first digits of the SHA-256 value of its NINA.Image.dll" : "Processors and instruction sets of the process";

            public string GetValue(Summary summary, BenchmarkCase benchmarkCase) {
                var job = JobName.Parse(benchmarkCase.Job);
                return getValue((job.Setup, job.Build));
            }

            public string GetValue(Summary summary, BenchmarkCase benchmarkCase, SummaryStyle style) {
                return GetValue(summary, benchmarkCase);
            }

            public bool IsAvailable(Summary summary) {
                return true;
            }

            public bool IsDefault(Summary summary, BenchmarkCase benchmarkCase) {
                return false;
            }
        }

        /// <summary>
        /// Runs both builds of a comparison directly after each other, so that a slow change of the load on the PC affects both.
        /// </summary>
        private sealed class BuildComparisonOrderer : IOrderer {
            public bool SeparateLogicalGroups => true;

            public IEnumerable<BenchmarkCase> GetExecutionOrder(ImmutableArray<BenchmarkCase> benchmarksCase, IEnumerable<BenchmarkLogicalGroupRule>? order = null) {
                return Sort(benchmarksCase);
            }

            public IEnumerable<BenchmarkCase> GetSummaryOrder(ImmutableArray<BenchmarkCase> benchmarksCases, Summary summary) {
                return Sort(benchmarksCases);
            }

            public string? GetHighlightGroupKey(BenchmarkCase benchmarkCase) {
                return null;
            }

            public string GetLogicalGroupKey(ImmutableArray<BenchmarkCase> allBenchmarksCases, BenchmarkCase benchmarkCase) {
                return $"{benchmarkCase.Parameters.DisplayInfo}-{JobName.Parse(benchmarkCase.Job).Setup}";
            }

            public IEnumerable<IGrouping<string, BenchmarkCase>> GetLogicalGroupOrder(IEnumerable<IGrouping<string, BenchmarkCase>> logicalGroups, IEnumerable<BenchmarkLogicalGroupRule>? order = null) {
                return logicalGroups;
            }

            private IEnumerable<BenchmarkCase> Sort(ImmutableArray<BenchmarkCase> benchmarks) {
                return benchmarks
                    .GroupBy(benchmark => GetLogicalGroupKey(benchmarks, benchmark))
                    .OrderBy(group => ImagePipelineWorkload.Frames.ToList().IndexOf((string)group.First().Parameters["Frame"]))
                    .ThenBy(group => ImagePipelineWorkload.Stages.ToList().IndexOf((string?)group.First().Parameters["Stage"] ?? string.Empty))
                    .ThenBy(group => ProcessorSetup.Selected.ToList().FindIndex(setup => setup.Name == JobName.Parse(group.First().Job).Setup))
                    .SelectMany(group => group.OrderByDescending(benchmark => benchmark.Job.Meta.Baseline));
            }
        }
    }

    /// <summary>
    /// Identifies a job by its name, because BenchmarkDotNet hands out copies of the jobs.
    /// </summary>
    internal sealed record JobName(string BuildName, string Setup, bool IsShort) {
        public BenchmarkBuild Build => BenchmarkBuild.All.Single(build => build.Name == BuildName);

        public static JobName Parse(Job job) {
            var parts = job.Id.Split('-');
            return new JobName(parts[0], parts[1], parts.Length > 2);
        }

        public override string ToString() {
            return $"{BuildName}-{Setup}{(IsShort ? "-Short" : string.Empty)}";
        }
    }
}
