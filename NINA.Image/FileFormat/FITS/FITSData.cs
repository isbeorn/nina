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
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace NINA.Image.FileFormat.FITS {
    public class FITSData {
        public ushort[] Data { get; }

        public FITSData(ushort[] data) {
            this.Data = data;
        }

        public unsafe void Write(Stream s) {
            const int pixelsPerChunk = 128 * 1024;

            // A pooled array of this size could keep the memory of released raw data in use, see ScratchMemory
            ushort* chunk = (ushort*)NativeMemory.Alloc(pixelsPerChunk, sizeof(ushort));

            try {
                /* Write image data */
                for (int start = 0; start < this.Data.Length; start += pixelsPerChunk) {
                    var pixels = this.Data.AsSpan(start, Math.Min(pixelsPerChunk, this.Data.Length - start));
                    var encoded = new Span<ushort>(chunk, pixels.Length);
                    Encode(pixels, encoded);
                    s.Write(MemoryMarshal.AsBytes(encoded));
                }
            } finally {
                NativeMemory.Free(chunk);
            }
        }

        /// <summary>
        /// FITS stores the pixels as big endian signed values with an offset of 32768 (BZERO). Subtracting the offset is the same as flipping the highest bit.
        /// </summary>
        private static void Encode(ReadOnlySpan<ushort> pixels, Span<ushort> encoded) {
            const ushort signBit = 0x8000;
            int i = 0;

            if (Vector128.IsHardwareAccelerated) {
                var pixelVectors = MemoryMarshal.Cast<ushort, Vector128<ushort>>(pixels);
                var encodedVectors = MemoryMarshal.Cast<ushort, Vector128<ushort>>(encoded);
                var signBits = Vector128.Create(signBit);

                for (int v = 0; v < pixelVectors.Length; v++) {
                    var signed = pixelVectors[v] ^ signBits;
                    encodedVectors[v] = (signed << 8) | (signed >>> 8);
                }

                i = pixelVectors.Length * Vector128<ushort>.Count;
            }

            for (; i < pixels.Length; i++) {
                encoded[i] = BinaryPrimitives.ReverseEndianness((ushort)(pixels[i] ^ signBit));
            }
        }
    }
}