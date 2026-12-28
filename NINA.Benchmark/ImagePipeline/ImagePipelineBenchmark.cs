#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Image.ImageData;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Threading;

namespace NINA.Benchmark.ImagePipeline {

    /// <summary>
    /// The complete processing of a new exposure. As in the application, frames follow each other without an additional
    /// garbage collection and the previous result stays alive until the next one is ready.
    /// </summary>
    [Config(typeof(ImagePipelineFrameConfig))]
    public class ImagePipelineFrameBenchmark : ImagePipelineBenchmark {
        protected override string StageName => ImagePipelineWorkload.CompleteFrame;
    }

    /// <summary>
    /// Single stages of the catalogue with a garbage collection before each call.
    /// </summary>
    [Config(typeof(ImagePipelineStageConfig))]
    public class ImagePipelineStageBenchmark : ImagePipelineBenchmark {

        [ParamsSource(nameof(Stages))]
        public string Stage { get; set; } = string.Empty;

        public static IEnumerable<string> Stages => ImagePipelineWorkload.Stages;

        protected override string StageName => Stage;
    }

    [MemoryDiagnoser(displayGenColumns: false)]
    public abstract class ImagePipelineBenchmark {
        private ProbeServices services = null!;
        private ProbeImage source = null!;
        private ProbeStage? sharedStage;
        private ProbeStage stage = null!;
        private object? input;
        private object? result;
        private string workDirectory = null!;

        [ParamsSource(nameof(Frames))]
        public string Frame { get; set; } = string.Empty;

        public static IEnumerable<string> Frames => ImagePipelineWorkload.Frames;

        protected abstract string StageName { get; }

        [GlobalSetup]
        public void Setup() {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            BenchmarkProcess.Verify();

            // RenderedImage keeps the dispatcher of the thread that initializes it for thumbnails.
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            RuntimeHelpers.RunClassConstructor(typeof(RenderedImage).TypeHandle);

            workDirectory = Path.Combine(Path.GetTempPath(), $"nina-benchmark-{Environment.ProcessId}");
            CoreUtil.APPLICATIONTEMPPATH = Path.Combine(workDirectory, "nina");
            Logger.SetLogLevel(LogLevelEnum.ERROR);

            services = new ProbeServices();
            source = Wait(() => ProbeImage.LoadAsync(services, ImagePipelineWorkload.Corpus, Frame));

            // The complete frame copies the pixels itself and loading starts from a file, so neither finds values of an earlier call.
            var sourceStage = CreateStage(source);
            sharedStage = sourceStage.IsFrameLoop || StageName.StartsWith("load/", StringComparison.Ordinal) ? sourceStage : null;
        }

        /// <summary>
        /// Images create several values on first use and keep them, which would make a second call with the same image cheaper
        /// than the first one. Every call therefore gets a copy of the pixels in new objects, processed up to the measured stage.
        /// </summary>
        [IterationSetup]
        public void PrepareCall() {
            stage = sharedStage ?? CreateStage(Wait(source.CopyAsync));
            input = Wait(stage.Prepare);
        }

        [Benchmark]
        [STAThread]
        public object? Run() {
            result = Wait(() => stage.Run(input));
            return result;
        }

        [IterationCleanup]
        public void CleanupCall() {
            ImagePipelineProbe.Discard(result);
            input = null;

            if (!stage.IsFrameLoop) {
                result = null;
            }
        }

        [GlobalCleanup]
        public void Cleanup() {
            Logger.CloseAndFlush();

            if (Directory.Exists(workDirectory)) {
                Directory.Delete(workDirectory, recursive: true);
            }
        }

        private ProbeStage CreateStage(ProbeImage image) {
            return new ImagePipelineStages(services, image, workDirectory, collectPerFrame: true)
                .Create()
                .FirstOrDefault(candidate => candidate.Name == StageName)
                ?? throw new InvalidOperationException($"{Frame} has no stage {StageName}.");
        }

        /// <summary>
        /// Continuations and thumbnails need the dispatcher of this thread, so it keeps running while a stage works.
        /// </summary>
        private static T Wait<T>(Func<Task<T>> run) {
            var task = run();

            if (!task.IsCompleted) {
                var loop = new DispatcherFrame();
                task.ContinueWith(_ => loop.Continue = false, TaskScheduler.Default);
                Dispatcher.PushFrame(loop);
            }

            return task.GetAwaiter().GetResult();
        }
    }
}
