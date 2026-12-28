#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Utility;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using System;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Image.FileFormat.FITS {

    /// <summary>
    /// Specification:
    /// https://fits.gsfc.nasa.gov/fits_standard.html
    /// http://archive.stsci.edu/fits/fits_standard/fits_standard.html
    /// </summary>
    public class FITS {

        public FITS(ushort[] data, int width, int height) {
            this.Header = new FITSHeader(width, height);
            this.Data = new FITSData(data);
        }


        public static Task<IImageData> Load(Uri filePath, bool isBayered, IImageDataFactory imageDataFactory, CancellationToken ct) {
            return Task.Run<IImageData>(() => LoadInternal(filePath, isBayered, imageDataFactory, ct), ct);
        }

        [SecurityCritical]
        private static IImageData LoadInternal(Uri filePath, bool isBayered, IImageDataFactory imageDataFactory, CancellationToken ct) {
            IntPtr fitsPtr = IntPtr.Zero;
            IntPtr buffer = IntPtr.Zero;
            try {
                // Read into unmanaged memory and let cfitsio open it from there, as cfitsio cannot open paths with non-ASCII characters
                buffer = ReadFile(filePath.LocalPath, out var size);
                UIntPtr deltaSize = UIntPtr.Zero;

                CfitsioNative.fits_open_memory(out fitsPtr, string.Empty, CfitsioNative.IOMODE.READONLY, ref buffer, ref size, ref deltaSize, IntPtr.Zero, out var status);
                CfitsioNative.CheckStatus("fits_open_memory", status);

                try {
                    CfitsioNative.fits_read_key_long(fitsPtr, "NAXIS1");
                } catch {
                    // When NAXIS1 does not exist, try at the last HDU - e.g. when the image is tile compressed
                    CfitsioNative.fits_get_num_hdus(fitsPtr, out int hdunum, out status);
                    CfitsioNative.CheckStatus("fits_get_num_hdus", status);
                    if (hdunum > 1) {
                        CfitsioNative.fits_movabs_hdu(fitsPtr, hdunum, out var hdutypenow, out status);
                        CfitsioNative.CheckStatus("fits_movabs_hdu", status);
                    }
                }

                // cfitsio expects complete blocks, so an incomplete file is rejected before its pixels are read
                ThrowIfTruncated(fitsPtr, (long)size.ToUInt64(), filePath.LocalPath);

                // Check if the image is compressed
                var compressionFlag = CfitsioNative.fits_is_compressed_image(fitsPtr, out status);
                CfitsioNative.CheckStatus("fits_is_compressed_image", status);
                if (compressionFlag > 0) {
                    DecompressToMemory(fitsPtr, out var decompressed, out var decompressedSize);

                    // Free resources for current file. cfitsio releases the handle even when closing fails
                    CfitsioNative.fits_close_file(fitsPtr, out status);
                    fitsPtr = IntPtr.Zero;
                    Marshal.FreeHGlobal(buffer);
                    buffer = decompressed;
                    size = decompressedSize;
                    CfitsioNative.CheckStatus("fits_close_file", status);

                    CfitsioNative.fits_open_memory(out fitsPtr, string.Empty, CfitsioNative.IOMODE.READONLY, ref buffer, ref size, ref deltaSize, IntPtr.Zero, out status);
                    CfitsioNative.CheckStatus("fits_open_memory", status);
                }

                var dimensions = CfitsioNative.fits_read_key_long(fitsPtr, "NAXIS");
                if (dimensions > 2) {
                    Logger.Warning("Reading debayered FITS images not supported. Reading the first 2 axes to get a monochrome image");
                }

                var width = (int)CfitsioNative.fits_read_key_long(fitsPtr, "NAXIS1");
                var height = (int)CfitsioNative.fits_read_key_long(fitsPtr, "NAXIS2");
                var bitPix = (CfitsioNative.BITPIX)(int)CfitsioNative.fits_read_key_long(fitsPtr, "BITPIX");

                // cfitsio needs one start index per axis. Starting every further axis at 1 reads the first plane
                var pixels = CfitsioNative.read_ushort_pixels(fitsPtr, bitPix, (int)Math.Max(2, dimensions), width * height);

                //Translate CFITSio into N.I.N.A. FITSHeader
                FITSHeader header = new FITSHeader(width, height);
                CfitsioNative.fits_get_hdrspace(fitsPtr, out var numKeywords, out var numMoreKeywords, out status);
                CfitsioNative.CheckStatus("fits_get_hdrspace", status);
                for (int headerIdx = 1; headerIdx <= numKeywords; ++headerIdx) {
                    CfitsioNative.fits_read_keyn(fitsPtr, headerIdx, out var keyName, out var keyValue, out var keyComment);

                    if (string.IsNullOrEmpty(keyValue) || keyName.Equals("COMMENT") || keyName.Equals("HISTORY")) {
                        continue;
                    }

                    if (keyValue.Equals("T")) {
                        header.Add(keyName, true, keyComment);
                    } else if (keyValue.Equals("F")) {
                        header.Add(keyName, false, keyComment);
                    } else if (keyValue.StartsWith("'")) {
                        // Treat as a string
                        keyValue = $"{keyValue.TrimStart('\'').TrimEnd('\'', ' ').Replace(@"''", @"'")}";
                        header.Add(keyName, keyValue, keyComment);

                    } else if (keyValue.Contains(".")) {
                        if (double.TryParse(keyValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) {
                            header.Add(keyName, value, keyComment);
                        }
                    } else {
                        if (int.TryParse(keyValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)) {
                            header.Add(keyName, value, keyComment);
                        } else {
                            // Treat as a string
                            keyValue = $"{keyValue.TrimStart('\'').TrimEnd('\'', ' ').Replace(@"''", @"'")}";
                            header.Add(keyName, keyValue, keyComment);
                        }
                    }
                }

                var metaData = new ImageMetaData();
                try {
                    metaData = header.ExtractMetaData();
                } catch (Exception ex) {
                    Logger.Error(ex.Message);
                }
                return imageDataFactory.CreateBaseImageData(pixels, width, height, 16, isBayered, metaData);

            } catch (AccessViolationException ex) {
                Logger.Error($"{nameof(FITS)} - Access Violation Exception occurred during cfitsio load!", ex);
                throw new Exception($"Unable to load FITS file from {filePath.LocalPath}");
            } finally {
                if (fitsPtr != IntPtr.Zero) {
                    CfitsioNative.fits_close_file(fitsPtr, out var status);
                }
                if (buffer != IntPtr.Zero) {
                    Marshal.FreeHGlobal(buffer);
                }
            }
        }

        private const int BlockSize = 2880;

        private static IntPtr ReadFile(string path, out UIntPtr size) {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 0, FileOptions.SequentialScan);
            var length = stream.Length;
            if (length > int.MaxValue) {
                throw new IOException($"The file {path} is too large");
            }

            // cfitsio reads whole blocks. Keep the rest of the last one readable, for files that lack its padding
            var capacity = checked((int)((length + BlockSize - 1) / BlockSize * BlockSize));
            var buffer = Marshal.AllocHGlobal(capacity);
            try {
                unsafe {
                    var content = new Span<byte>((void*)buffer, capacity);
                    stream.ReadExactly(content[..(int)length]);
                    content[(int)length..].Clear();
                }
            } catch {
                Marshal.FreeHGlobal(buffer);
                throw;
            }

            size = new UIntPtr((uint)length);
            return buffer;
        }

        [DllImport("cfitsionative.dll", EntryPoint = "ffghadll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int fits_get_hduaddrll(IntPtr fptr, out long headerStart, out long dataStart, out long dataEnd, out int status);

        /// <summary>
        /// Throws when the file ends before the data of the current image does. The padding of the last block is not required
        /// </summary>
        private static void ThrowIfTruncated(IntPtr fitsPtr, long size, string path) {
            fits_get_hduaddrll(fitsPtr, out _, out var dataStart, out _, out var status);
            CfitsioNative.CheckStatus("fits_get_hduaddrll", status);

            var axes = CfitsioNative.fits_read_key_long(fitsPtr, "NAXIS");
            long count = axes > 0 ? 1 : 0;
            for (var axis = 1; axis <= axes; axis++) {
                var length = CfitsioNative.fits_read_key_long(fitsPtr, "NAXIS" + axis);
                // Saturate, as a damaged header can claim any size
                count = length > 0 && count > long.MaxValue / length ? long.MaxValue : count * length;
            }

            long parameterCount = 0;
            try {
                parameterCount = CfitsioNative.fits_read_key_long(fitsPtr, "PCOUNT");
            } catch (CfitsioNative.cfitsioException) {
                // Only extensions have a heap
            }

            var bytesPerElement = Math.Abs((int)CfitsioNative.fits_read_key_long(fitsPtr, "BITPIX")) / 8;
            if (count > (size - dataStart) / bytesPerElement - parameterCount) {
                throw new IOException($"The FITS file {path} is incomplete. It ends before the image data does");
            }
        }

        /// <summary>
        /// Decompresses the current image into a FITS file that only exists in unmanaged memory. The caller frees the memory
        /// </summary>
        private static void DecompressToMemory(IntPtr source, out IntPtr memory, out UIntPtr size) {
            // cfitsio keeps the addresses of these two locals until the file is closed and updates them when it reallocates
            // One FITS block. cfitsio grows the memory while writing
            var capacity = new IntPtr(2880);
            var pointer = Marshal.AllocHGlobal(capacity);
            var target = IntPtr.Zero;
            var succeeded = false;
            try {
                CfitsioNative.fits_create_memfile(out target, ref pointer, ref capacity, new IntPtr(1024 * 1024), reallocate, out var status);
                CfitsioNative.CheckStatus("fits_create_memfile", status);

                CfitsioNative.fits_img_decompress(source, target, out status);
                CfitsioNative.CheckStatus("fits_img_decompress", status);

                CfitsioNative.fits_close_file(target, out status);
                target = IntPtr.Zero;
                CfitsioNative.CheckStatus("fits_close_file", status);

                memory = pointer;
                size = new UIntPtr((ulong)capacity.ToInt64());
                succeeded = true;
            } finally {
                if (target != IntPtr.Zero) {
                    CfitsioNative.fits_close_file(target, out var status);
                }
                if (!succeeded) {
                    Marshal.FreeHGlobal(pointer);
                }
            }
        }

        // cfitsio expects a null pointer when the memory cannot be grown. An exception must not cross into native code
        private static readonly CfitsioNative.MemReallocDelegate reallocate = (pointer, newSize) => {
            try {
                return Marshal.ReAllocHGlobal(pointer, newSize);
            } catch (OutOfMemoryException) {
                return IntPtr.Zero;
            }
        };

        public FITSHeader Header { get; }

        public FITSData Data { get; }

        /// <summary>
        /// Fills FITS Header Cards using all available ImageMetaData information
        /// </summary>
        /// <param name="metaData"></param>
        public void PopulateHeaderCards(ImageMetaData metaData) {
            this.Header.PopulateFromMetaData(metaData);
        }

        public void Write(Stream s) {
            this.Header.Write(s);

            this.Data.Write(s);

            long remainingBlockPadding = (long)Math.Ceiling((double)s.Position / (double)BLOCKSIZE) * (long)BLOCKSIZE - s.Position;
            //Pad remaining FITS block with zero values
            if (remainingBlockPadding > 0) {
                s.Write(new byte[remainingBlockPadding], 0, (int)remainingBlockPadding);
            }
        }

        /* Header card size Specification: http://archive.stsci.edu/fits/fits_standard/node29.html#SECTION00912100000000000000 */
        public const int HEADERCARDSIZE = 80;
        /* Blocksize specification: http://archive.stsci.edu/fits/fits_standard/node13.html#SECTION00810000000000000000 */
        public const int BLOCKSIZE = 2880;
        public const int BITPIX_BYTE = 8;
        public const int BITPIX_SHORT = 16;
        public const int BITPIX_INT = 32;
        public const int BITPIX_LONG = 64;
        public const int BITPIX_FLOAT = -32;
        public const int BITPIX_DOUBLE = -64;
    }
}