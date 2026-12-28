#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using NINA.ViewModel;
using NUnit.Framework;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.Test.ViewModel {

    [TestFixture]
    public class ReplacedFrameCollectorTest {
        private static readonly TimeSpan slowExposure = TimeSpan.FromSeconds(3);

        private readonly ManualClock clock = new ManualClock();
        private ConcurrentQueue<bool> collections = null!;
        private bool isMemoryTight;
        private ReplacedFrameCollector sut = null!;

        [SetUp]
        public void SetUp() {
            collections = new ConcurrentQueue<bool>();
            isMemoryTight = false;
            sut = new ReplacedFrameCollector(collections.Enqueue, () => isMemoryTight, clock);
        }

        [Test]
        public void OnFrameReplaced_Exposures_CollectOnceEachAfterThePanelHasDrawnTheFrame([Values("Gray16", "Rgb48")] string format) {
            BitmapSource frame = CreateFrame(format == "Gray16" ? PixelFormats.Gray16 : PixelFormats.Rgb48, 4000, 3000);
            bool blocks = format == "Rgb48";

            for (int exposure = 1; exposure <= 2; exposure++) {
                var panel = new TaskCompletionSource();
                clock.Now += slowExposure;
                sut.OnFrameReplaced(frame, panel.Task, isNextFrameWaiting: false);

                Thread.Sleep(100);
                collections.Should().HaveCount(exposure - 1, "the panel still holds the replaced frame");
                panel.SetResult();
                WaitForCollections(exposure);
            }

            Thread.Sleep(100);
            collections.Should().Equal(blocks, blocks);
        }

        [Test]
        public void OnFrameReplaced_PanelNeverDraws_CollectsWithTheNextFrame() {
            BitmapSource frame = CreateFrame(PixelFormats.Gray16, 4000, 3000);

            for (int exposure = 1; exposure <= 3; exposure++) {
                clock.Now += slowExposure;
                sut.OnFrameReplaced(frame, new TaskCompletionSource().Task, isNextFrameWaiting: false);
                collections.Should().HaveCount(exposure - 1);
            }
        }

        [Test]
        public void OnFrameReplaced_PanelSkipsAFrame_CollectsOnceForItAndOnceForTheNextOne() {
            BitmapSource frame = CreateFrame(PixelFormats.Gray16, 4000, 3000);
            var skipped = new TaskCompletionSource();
            var drawn = new TaskCompletionSource();

            sut.OnFrameReplaced(frame, skipped.Task, isNextFrameWaiting: false);
            sut.OnFrameReplaced(frame, drawn.Task, isNextFrameWaiting: false);
            collections.Should().HaveCount(1);
            drawn.SetResult();
            WaitForCollections(2);
            skipped.SetResult();

            Thread.Sleep(100);
            collections.Should().HaveCount(2);
        }

        [Test]
        public void OnFrameReplaced_NextFrameIsWaiting_CollectsOnceWithoutWaitingForThePanel() {
            BitmapSource frame = CreateFrame(PixelFormats.Gray16, 4000, 3000);
            var panel = new TaskCompletionSource();

            sut.OnFrameReplaced(frame, panel.Task, isNextFrameWaiting: true);
            collections.Should().HaveCount(1);
            panel.SetResult();

            Thread.Sleep(100);
            collections.Should().HaveCount(1);
        }

        [Test]
        public void OnFrameReplaced_FastMonoSeries_Blocks() {
            BitmapSource frame = CreateFrame(PixelFormats.Gray16, 4000, 3000);

            ShowFrame(frame);
            WaitForCollections(1);
            clock.Now += TimeSpan.FromSeconds(1);
            ShowFrame(frame);
            WaitForCollections(2);

            collections.Should().Equal(false, true);
        }

        [Test]
        public void OnFrameReplaced_MemoryIsTight_Blocks() {
            isMemoryTight = true;

            ShowFrame(CreateFrame(PixelFormats.Gray16, 4000, 3000));
            WaitForCollections(1);

            collections.Should().Equal(true);
        }

        [Test]
        public void OnFrameReplaced_SmallFrames_ShareOneCollection() {
            BitmapSource frame = CreateFrame(PixelFormats.Gray16, 640, 480);

            ShowFrames(36);
            Thread.Sleep(100);
            collections.Should().BeEmpty();
            ShowFrames(1);
            WaitForCollections(1);

            ShowFrames(35);
            Thread.Sleep(100);
            collections.Should().HaveCount(1);
            ShowFrames(1);
            WaitForCollections(2);

            void ShowFrames(int count) {
                for (int i = 0; i < count; i++) {
                    ShowFrame(frame);
                }
            }
        }

        [Test]
        public void OnFrameReplaced_SmallFrameAfterLargeOne_ReleasesTheLargeOne([Values("Gray16", "Rgb48")] string format) {
            PixelFormat pixelFormat = format == "Gray16" ? PixelFormats.Gray16 : PixelFormats.Rgb48;
            ShowFrame(CreateFrame(pixelFormat, 4000, 3000));
            WaitForCollections(1);
            clock.Now += slowExposure;

            ShowFrame(CreateFrame(pixelFormat, 640, 480));

            WaitForCollections(2);
        }

        [Test]
        public void OnFrameReplaced_SmallFramesWhileMemoryIsTight_BlockEachTime() {
            BitmapSource frame = CreateFrame(PixelFormats.Gray16, 640, 480);
            isMemoryTight = true;

            ShowFrame(frame);
            WaitForCollections(1);
            ShowFrame(frame);
            WaitForCollections(2);

            collections.Should().Equal(true, true);
        }

        private void ShowFrame(BitmapSource frame) {
            sut.OnFrameReplaced(frame, Task.CompletedTask, isNextFrameWaiting: false);
        }

        private void WaitForCollections(int count) {
            SpinWait.SpinUntil(() => collections.Count >= count, TimeSpan.FromSeconds(10));
            collections.Should().HaveCount(count);
        }

        private static BitmapSource CreateFrame(PixelFormat format, int width, int height) {
            int stride = width * format.BitsPerPixel / 8;
            BitmapSource frame = BitmapSource.Create(width, height, 96, 96, format, null, new byte[stride * height], stride);
            frame.Freeze();
            return frame;
        }

        private class ManualClock : TimeProvider {
            public TimeSpan Now { get; set; }

            public override long TimestampFrequency => TimeSpan.TicksPerSecond;

            public override long GetTimestamp() => Now.Ticks;
        }
    }
}
