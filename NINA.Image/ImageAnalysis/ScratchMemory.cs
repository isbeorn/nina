#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace NINA.Image.ImageAnalysis {

    /// <summary>
    /// Lends uninitialized memory for the large temporary data of an image. The largest returned block is kept for the next image, because
    /// new memory has to be mapped page by page. It is released when nobody needs it for a while.
    /// ArrayPool.Shared is not suited for this size. It keeps an array for each thread that ever returned one, and an array that lies next to
    /// the raw data of an image keeps that memory in use after the image is gone.
    /// </summary>
    internal sealed unsafe class ScratchMemory {
        private readonly Lock sync = new();
        private readonly TimeSpan keepTime;
        private readonly Timer releaseTimer;
        private byte* kept;
        private int keptLength;

        public ScratchMemory(TimeSpan keepTime) {
            this.keepTime = keepTime;
            releaseTimer = new Timer(_ => Release());
        }

        public static ScratchMemory Shared { get; } = new(TimeSpan.FromMinutes(1));

        internal int KeptLength {
            get {
                lock (sync) {
                    return keptLength;
                }
            }
        }

        /// <summary>
        /// Gets memory with any content. It has to be disposed, and only the caller may use it until then. Several buffers for the same work
        /// should share one block, because only one is kept.
        /// </summary>
        public Block Rent(int length) {
            ArgumentOutOfRangeException.ThrowIfNegative(length);

            byte* memory;
            int capacity;

            lock (sync) {
                memory = kept;
                capacity = keptLength;
                kept = null;
                keptLength = 0;
            }

            if (memory == null || capacity < length) {
                NativeMemory.Free(memory);
                memory = (byte*)NativeMemory.Alloc((nuint)length);
                capacity = length;
            }

            return new Block(this, memory, capacity, length);
        }

        private void Return(byte* memory, int capacity) {
            byte* unused = memory;

            lock (sync) {
                if (capacity > keptLength) {
                    unused = kept;
                    kept = memory;
                    keptLength = capacity;
                }

                releaseTimer.Change(keepTime, Timeout.InfiniteTimeSpan);
            }

            NativeMemory.Free(unused);
        }

        private void Release() {
            byte* memory;

            lock (sync) {
                memory = kept;
                kept = null;
                keptLength = 0;
            }

            NativeMemory.Free(memory);
        }

        public readonly ref struct Block {
            private readonly ScratchMemory owner;
            private readonly byte* memory;
            private readonly int capacity;

            internal Block(ScratchMemory owner, byte* memory, int capacity, int length) {
                this.owner = owner;
                this.memory = memory;
                this.capacity = capacity;
                Span = new Span<byte>(memory, length);
            }

            public Span<byte> Span { get; }

            public void Dispose() {
                owner.Return(memory, capacity);
            }
        }
    }
}
