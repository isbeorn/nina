#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using K4os.Compression.LZ4;
using NINA.Core.Enum;
using NINA.Core.Utility;
using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Security.Cryptography;
using System.Text;

namespace NINA.Image.FileFormat.XISF {

    public class XISFData {
        // The data block is the start of one of these buffers. Both are null when it is identical to the pixels and nobody asked for a copy.
        private byte[] block;
        private unsafe void* nativeBlock;
        private readonly int blockLength;
        private readonly Array pixels;

        /// <summary>
        /// Image data array
        /// </summary>
        public byte[] Data {
            get {
                if (block?.Length != blockLength) {
                    block = Block.ToArray();
                }

                return block;
            }
        }

        private unsafe ReadOnlySpan<byte> Block {
            get {
                if (nativeBlock != null) {
                    return new ReadOnlySpan<byte>(nativeBlock, blockLength);
                }

                return block == null ? AsBytes(pixels) : block.AsSpan(0, blockLength);
            }
        }

        /// <summary>
        /// Uncompressed array size in bytes
        /// </summary>
        public uint Size { get; } = 0;

        /// <summary>
        /// Array compression algorithm
        /// </summary>
        public XISFCompressionTypeEnum CompressionType { get; private set; }

        /// <summary>
        /// Array compression algorithm textual name
        /// </summary>
        public string CompressionName { get; private set; }

        /// <summary>
        /// Compressed array size in bytes. -1 for an uncompressed array
        /// </summary>
        public uint CompressedSize { get; } = 0;

        /// <summary>
        /// Perform byte shuffling on the byte array prior to compression
        /// </summary>
        public bool ByteShuffling { get; private set; }

        /// <summary>
        /// Length in bytes of a data item for the shuffling algorithm
        /// </summary>
        public int ShuffleItemSize { get; private set; } = 0;

        /// <summary>
        /// XISF block checksum algorithm
        /// </summary>
        public XISFChecksumTypeEnum ChecksumType { get; }

        /// <summary>
        /// XISF block checksum algorithm textual name
        /// </summary>
        public string ChecksumName { get; private set; }

        /// <summary>
        /// XISF block checksum value. Empty if no checksum applied
        /// </summary>
        public string Checksum { get; private set; }

        public XISFData(ushort[] data, FileSaveInfo fileSaveInfo) : this(data, sizeof(ushort), fileSaveInfo, copyPixels: true) {
        }

        public XISFData(int[] data, FileSaveInfo fileSaveInfo) : this(data, sizeof(uint), fileSaveInfo, copyPixels: true) {
        }

        public XISFData(uint[] data, FileSaveInfo fileSaveInfo) : this(data, sizeof(uint), fileSaveInfo, copyPixels: true) {
        }

        /// <param name="data">Array of 16 or 32 bit pixels</param>
        /// <param name="itemSize">Size of one pixel in bytes</param>
        /// <param name="fileSaveInfo">Compression and checksum to use</param>
        /// <param name="copyPixels">
        /// False when the pixels do not change until the data is saved. An uncompressed block then needs no memory of its own
        /// and a compressed one can be in native memory, which the caller has to free with <see cref="Free"/>.
        /// </param>
        internal XISFData(Array data, int itemSize, FileSaveInfo fileSaveInfo, bool copyPixels) {
            CompressionType = fileSaveInfo.XISFCompressionType;
            ChecksumType = fileSaveInfo.XISFChecksumType;
            ByteShuffling = fileSaveInfo.XISFByteShuffling;
            ShuffleItemSize = itemSize;

            ReadOnlySpan<byte> pixelBytes = AsBytes(data);
            Size = (uint)pixelBytes.Length;

            try {
                if (CompressionType != XISFCompressionTypeEnum.NONE) {
                    blockLength = Compress(pixelBytes, useNativeMemory: !copyPixels);
                }

                if (CompressionType == XISFCompressionTypeEnum.NONE) {
                    Free();
                    pixels = data;
                    block = copyPixels ? pixelBytes.ToArray() : null;
                    blockLength = pixelBytes.Length;
                } else {
                    CompressedSize = (uint)blockLength;
                }

                ComputeChecksum();
            } catch {
                Free();
                throw;
            }
        }

        /// <summary>
        /// Frees the native memory of a compressed block. The data block is not available anymore afterwards.
        /// </summary>
        internal unsafe void Free() {
            NativeMemory.Free(nativeBlock);
            nativeBlock = null;
        }

        /// <summary>
        /// Write image data to stream
        /// </summary>
        /// <param name="s"></param>
        /// <remarks>XISF's default endianess is little endian</remarks>
        internal void Save(Stream s) {
            s.WriteInParts(Block);
        }

        private static ReadOnlySpan<byte> AsBytes(Array data) {
            return MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetArrayDataReference(data), Buffer.ByteLength(data));
        }

        /// <summary>
        /// Compress the pixels with the requested algorithm. Resets the compression type when the result is bigger than the pixels.
        /// </summary>
        /// <returns>Number of bytes in use at the start of the block</returns>
        private int Compress(ReadOnlySpan<byte> pixelBytes, bool useNativeMemory) {
            int compressedSize;

            using (MyStopWatch.Measure($"XISF Compression = {CompressionType}")) {
                compressedSize = ByteShuffling
                    ? ShuffleAndEncode(pixelBytes, useNativeMemory)
                    : Encode(pixelBytes, useNativeMemory);
            }

            // Revert to the original pixels in case the compression is bigger than uncompressed
            if (compressedSize > pixelBytes.Length) {
                CompressionType = XISFCompressionTypeEnum.NONE;
                Logger.Debug("XISF output array is larger after compression. Image will be prepared uncompressed instead.");
            } else {
                double percentChanged = (1 - ((double)compressedSize / (double)pixelBytes.Length)) * 100;
                Logger.Debug($"XISF: {CompressionType} compressed {pixelBytes.Length} bytes to {compressedSize} bytes ({percentChanged.ToString("#.##")}%)");
            }

            return compressedSize;
        }

        /// <summary>
        /// The shuffled pixels are as big as the image and not needed after the compression. Native memory is given back right away,
        /// a managed array would stay until the next full garbage collection.
        /// </summary>
        private unsafe int ShuffleAndEncode(ReadOnlySpan<byte> pixelBytes, bool useNativeMemory) {
            void* scratch = NativeMemory.Alloc((nuint)pixelBytes.Length);

            try {
                var shuffled = new Span<byte>(scratch, pixelBytes.Length);
                Shuffle(pixelBytes, shuffled, ShuffleItemSize);
                int compressedSize = Encode(shuffled, useNativeMemory);
                CompressionName += "+sh";

                return compressedSize;
            } finally {
                NativeMemory.Free(scratch);
            }
        }

        private int Encode(ReadOnlySpan<byte> input, bool useNativeMemory) {
            switch (CompressionType) {
                case XISFCompressionTypeEnum.LZ4:
                case XISFCompressionTypeEnum.LZ4HC:
                    bool isFast = CompressionType == XISFCompressionTypeEnum.LZ4;
                    CompressionName = isFast ? "lz4" : "lz4hc";
                    Span<byte> lz4 = AllocateBlock(LZ4Codec.MaximumOutputSize(input.Length), useNativeMemory);
                    return LZ4Codec.Encode(input, lz4, isFast ? LZ4Level.L00_FAST : LZ4Level.L06_HC);

                case XISFCompressionTypeEnum.ZLIB:
                    CompressionName = "zlib";
                    using (var output = new MemoryStream(input.Length)) {
                        using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize, leaveOpen: true)) {
                            zlib.Write(input);
                        }

                        block = output.GetBuffer();
                        return (int)output.Length;
                    }

                case XISFCompressionTypeEnum.ZSTD:
                    CompressionName = "zstd";
                    using (var compressor = new ZstdSharp.Compressor(1)) {
                        Span<byte> zstd = AllocateBlock(ZstdSharp.Compressor.GetCompressBound(input.Length), useNativeMemory);
                        return compressor.Wrap(input, zstd);
                    }

                default:
                    throw new InvalidOperationException($"Unknown XISF compression {CompressionType}");
            }
        }

        /// <summary>
        /// The upper bound of the compressed size is bigger than the image. Native memory only occupies the part that is written
        /// and is given back right after the image is saved.
        /// </summary>
        private unsafe Span<byte> AllocateBlock(int size, bool useNativeMemory) {
            if (!useNativeMemory) {
                block = GC.AllocateUninitializedArray<byte>(size);
                return block;
            }

            nativeBlock = NativeMemory.Alloc((nuint)size);
            return new Span<byte>(nativeBlock, size);
        }

        /// <summary>
        /// Checksum the data block as configured.
        /// If the data block is compressed, we always checksum the compressed form, not the uncompressed form.
        /// </summary>
        private void ComputeChecksum() {
            using (MyStopWatch.Measure($"XISF Checksum = {ChecksumType}")) {
                (ChecksumName, byte[] hash) = ChecksumType switch {
                    XISFChecksumTypeEnum.SHA1 => ("sha-1", SHA1.HashData(Block)),
                    XISFChecksumTypeEnum.SHA256 => ("sha-256", SHA256.HashData(Block)),
                    XISFChecksumTypeEnum.SHA512 => ("sha-512", SHA512.HashData(Block)),
                    XISFChecksumTypeEnum.SHA3_256 => ("sha3-256", SHA3_256.HashData(Block)),
                    XISFChecksumTypeEnum.SHA3_512 => ("sha3-512", SHA3_512.HashData(Block)),
                    _ => (null, null)
                };
                Checksum = hash == null ? null : GetStringFromHash(hash);
            }
        }

        private static string GetStringFromHash(byte[] hash) {
            StringBuilder result = new StringBuilder();
            for (int i = 0; i < hash.Length; i++) {
                result.Append(hash[i].ToString("x2"));
            }
            return result.ToString();
        }

        public static byte[] Shuffle(byte[] unshuffled, int itemSize) {
            byte[] shuffled = new byte[unshuffled.Length];
            Shuffle(unshuffled, shuffled, itemSize);
            return shuffled;
        }

        /// <summary>
        /// Groups the bytes of all items by their position inside the item. Bytes after the last complete item are not written.
        /// </summary>
        internal static void Shuffle(ReadOnlySpan<byte> unshuffled, Span<byte> shuffled, int itemSize) {
            int numberOfItems = unshuffled.Length / itemSize;
            int vectorizedItems = 0;

            using (MyStopWatch.Measure("XISF Byte Shuffle")) {
                if (itemSize == sizeof(ushort) && Vector128.IsHardwareAccelerated) {
                    var items = MemoryMarshal.Cast<byte, Vector128<ushort>>(unshuffled);
                    var lowBytes = MemoryMarshal.Cast<byte, Vector128<byte>>(shuffled.Slice(0, numberOfItems));
                    var highBytes = MemoryMarshal.Cast<byte, Vector128<byte>>(shuffled.Slice(numberOfItems, numberOfItems));

                    for (int i = 0; i < lowBytes.Length; ++i) {
                        var first = items[2 * i];
                        var second = items[(2 * i) + 1];
                        lowBytes[i] = Vector128.Narrow(first, second);
                        highBytes[i] = Vector128.Narrow(first >>> 8, second >>> 8);
                    }

                    vectorizedItems = lowBytes.Length * Vector128<byte>.Count;
                }

                for (int j = 0; j < itemSize; ++j) {
                    int s = (j * numberOfItems) + vectorizedItems;
                    int u = (vectorizedItems * itemSize) + j;
                    for (int i = vectorizedItems; i < numberOfItems; ++i, ++s, u += itemSize) {
                        shuffled[s] = unshuffled[u];
                    }
                }
            }
        }

        public static byte[] Unshuffle(byte[] shuffled, int itemSize) {
            byte[] unshuffled = new byte[shuffled.Length];
            Unshuffle(shuffled, unshuffled, itemSize);
            return unshuffled;
        }

        /// <summary>
        /// Reverts <see cref="Shuffle(ReadOnlySpan{byte}, Span{byte}, int)"/>. Bytes after the last complete item are not written.
        /// </summary>
        internal static void Unshuffle(ReadOnlySpan<byte> shuffled, Span<byte> unshuffled, int itemSize) {
            int numberOfItems = shuffled.Length / itemSize;
            int vectorizedItems = 0;

            using (MyStopWatch.Measure("XISF Byte Unshuffle")) {
                if (itemSize == sizeof(ushort) && Vector128.IsHardwareAccelerated) {
                    var lowBytes = MemoryMarshal.Cast<byte, Vector128<byte>>(shuffled.Slice(0, numberOfItems));
                    var highBytes = MemoryMarshal.Cast<byte, Vector128<byte>>(shuffled.Slice(numberOfItems, numberOfItems));
                    var items = MemoryMarshal.Cast<byte, Vector128<ushort>>(unshuffled);

                    for (int i = 0; i < lowBytes.Length; ++i) {
                        var (lowFirst, lowSecond) = Vector128.Widen(lowBytes[i]);
                        var (highFirst, highSecond) = Vector128.Widen(highBytes[i]);
                        items[2 * i] = lowFirst | (highFirst << 8);
                        items[(2 * i) + 1] = lowSecond | (highSecond << 8);
                    }

                    vectorizedItems = lowBytes.Length * Vector128<byte>.Count;
                }

                for (int j = 0; j < itemSize; ++j) {
                    int s = (j * numberOfItems) + vectorizedItems;
                    int u = (vectorizedItems * itemSize) + j;
                    for (int i = vectorizedItems; i < numberOfItems; ++i, ++s, u += itemSize) {
                        unshuffled[u] = shuffled[s];
                    }
                }
            }
        }
    }
}