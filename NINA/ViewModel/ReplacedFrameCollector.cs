#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.ViewModel {

    /// <summary>
    /// The runtime alone reclaims replaced frames too late, because most of their memory is outside of the managed heap.
    /// One collection for each frame is enough when nothing holds the replaced frame anymore. The image panel holds it until
    /// it has drawn the new one, so the collection waits for that. The save and the thumbnail can hold their frame even longer.
    /// Then the collection for the next frame reclaims it. The same applies to the panel when frames arrive faster than they
    /// are processed: a waiting frame needs memory right away, so the collection does not wait either.
    /// </summary>
    internal class ReplacedFrameCollector {
        private const long LargeFrameBytes = 64 * 1024 * 1024;
        private static readonly TimeSpan fastSeriesInterval = TimeSpan.FromSeconds(2);

        private readonly Action<bool> collect;
        private readonly Func<bool> isMemoryTight;
        private readonly TimeProvider clock;
        private long? lastFrame;
        private long uncollectedBytes;
        private Task pendingFrame;

        public ReplacedFrameCollector() : this(Collect, IsMemoryTight, TimeProvider.System) {
        }

        /// <param name="collect">Collects garbage and gets whether it has to block all threads</param>
        internal ReplacedFrameCollector(Action<bool> collect, Func<bool> isMemoryTight, TimeProvider clock) {
            this.collect = collect;
            this.isMemoryTight = isMemoryTight;
            this.clock = clock;
        }

        /// <summary>
        /// A blocking collection stops all threads, including camera downloads and guiding. It is only necessary when a lot of
        /// memory is needed before a collection in the background is done, or when the memory of the computer runs out.
        /// Small frames share a collection, which costs far more than they do.
        /// </summary>
        /// <param name="newImage">Image of the new frame</param>
        /// <param name="whenShown">Completes when the image panel has drawn the new frame</param>
        /// <param name="isNextFrameWaiting">Whether the next frame is processed directly after the new one</param>
        public void OnFrameReplaced(BitmapSource newImage, Task whenShown, bool isNextFrameWaiting) {
            var frameBytes = GetFrameBytes(newImage);
            var isTight = isMemoryTight();

            uncollectedBytes += frameBytes;
            if (uncollectedBytes < LargeFrameBytes && !isTight) {
                return;
            }

            // The new frame stays in use for now. The collection that follows its replacement has to count it.
            uncollectedBytes = frameBytes;

            var isGray = newImage != null && newImage.CheckAccess() && newImage.Format == PixelFormats.Gray16;
            var isLargeColorFrame = !isGray && frameBytes >= LargeFrameBytes;
            var isFastSeries = lastFrame.HasValue && clock.GetElapsedTime(lastFrame.Value) < fastSeriesInterval;
            var isBlocking = isLargeColorFrame || isFastSeries || isTight;
            lastFrame = clock.GetTimestamp();

            // A collection is still pending when the panel is too slow or does not exist.
            var isPending = Interlocked.Exchange(ref pendingFrame, isNextFrameWaiting ? null : whenShown) != null;
            if (isPending || isNextFrameWaiting) {
                collect(isBlocking);
            }

            if (isNextFrameWaiting) {
                return;
            }

            whenShown.ContinueWith(
                _ => {
                    if (Interlocked.CompareExchange(ref pendingFrame, null, whenShown) == whenShown) {
                        collect(isBlocking);
                    }
                },
                TaskScheduler.Default);
        }

        /// <summary>
        /// Estimates the memory of the raw data and of the bitmaps. Twice the size of the shown one also covers the gray bitmap before it
        /// and the copy that the image panel draws.
        /// </summary>
        private static long GetFrameBytes(BitmapSource image) {
            if (image == null || !image.CheckAccess()) {
                return LargeFrameBytes;
            }

            var bytesPerPixel = sizeof(ushort) + 2 * image.Format.BitsPerPixel / 8;
            return (long)image.PixelWidth * image.PixelHeight * bytesPerPixel;
        }

        private static void Collect(bool blocking) {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking);
        }

        private static bool IsMemoryTight() {
            var memory = GC.GetGCMemoryInfo();
            return memory.MemoryLoadBytes >= memory.HighMemoryLoadThresholdBytes * 0.9;
        }
    }
}
