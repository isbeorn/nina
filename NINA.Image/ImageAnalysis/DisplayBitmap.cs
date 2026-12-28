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
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NINA.Image.ImageAnalysis {

    /// <summary>
    /// Creates copies of frames in a pixel format that WPF composes directly.
    /// Without them WPF converts the whole frame to Bgr32 on the UI thread when it first draws it.
    /// The pixel values equal the ones of that conversion.
    /// </summary>
    internal static unsafe class DisplayBitmap {
        private const int GrayLevels = ushort.MaxValue + 1;

        // A copy lives as long as its image. WPF ties the copies that it creates itself to the image in the same way.
        private static readonly ConditionalWeakTable<BitmapSource, Lazy<BitmapSource>> copies = new();

        private static readonly ConditionalWeakTable<BitmapSource, TaskCompletionSource> shown = new();

        private static readonly Lazy<byte[]> gray8Levels = new(CreateGray8Levels);

        private static int visibleViews;

        /// <summary>
        /// Images that are not frozen belong to another thread or can still change, so they never get a copy.
        /// </summary>
        public static bool NeedsCopy(BitmapSource image) {
            return image != null
                && image.CheckAccess()
                && image.IsFrozen
                && (image.Format == PixelFormats.Gray16 || image.Format == PixelFormats.Rgb48 || image.Format == PixelFormats.Bgr24);
        }

        /// <summary>
        /// Whether somebody already uses the display copy or a view is visible that is about to show it.
        /// </summary>
        public static bool IsCopyExpected(BitmapSource image) {
            return IsAnyViewVisible || image != null && copies.TryGetValue(image, out _);
        }

        public static bool IsAnyViewVisible => Volatile.Read(ref visibleViews) > 0;

        /// <summary>
        /// A view gets a new image through the dispatcher, sometimes later than the thumbnail of the same image is created.
        /// </summary>
        public static void OnViewVisibilityChanged(bool isVisible) {
            Interlocked.Add(ref visibleViews, isVisible ? 1 : -1);
        }

        /// <summary>
        /// Returns the display copy of the image, or the image itself when it needs none or the copy fails.
        /// WPF can show the image itself, too.
        /// </summary>
        public static BitmapSource Get(BitmapSource image) {
            if (!NeedsCopy(image)) {
                return image;
            }

            try {
                return copies.GetValue(image, static source => new Lazy<BitmapSource>(() => CreateCopy(source))).Value;
            } catch (Exception ex) {
                Logger.Error("Failed to create the display copy of an image", ex);
                return image;
            }
        }

        /// <summary>
        /// Completes when a panel has drawn the image and released the one before. Without a panel it never completes.
        /// </summary>
        public static Task WhenShown(BitmapSource image) {
            return image == null ? Task.CompletedTask : GetShown(image).Task;
        }

        public static void SetShown(BitmapSource image) {
            if (image != null) {
                GetShown(image).TrySetResult();
            }
        }

        private static TaskCompletionSource GetShown(BitmapSource image) {
            return shown.GetValue(image, static _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        }

        private delegate void RowConversion(ushort* from, byte* to, int width);

        private static BitmapSource CreateCopy(BitmapSource source) {
            var format = source.Format == PixelFormats.Gray16 ? PixelFormats.Gray8 : PixelFormats.Bgr32;
            var width = source.PixelWidth;
            var height = source.PixelHeight;
            var stride = (width * format.BitsPerPixel + 31) / 32 * 4;
            var size = checked(stride * height);

            // Caching the converter with a CachedBitmap would keep the source alive together with the copy.
            var pixels = (byte*)NativeMemory.Alloc((nuint)size);
            try {
                if (source.Format == PixelFormats.Gray16) {
                    ConvertRows(source, pixels, stride, ConvertGray16Row);
                } else if (source.Format == PixelFormats.Rgb48) {
                    ConvertRows(source, pixels, stride, ConvertRgb48Row);
                } else {
                    var converted = new FormatConvertedBitmap(source, format, null, 0);
                    converted.CopyPixels(new Int32Rect(0, 0, width, height), (IntPtr)pixels, size, stride);
                }

                var copy = BitmapSource.Create(width, height, source.DpiX, source.DpiY, format, null, (IntPtr)pixels, size, stride);
                copy.Freeze();
                return copy;
            } finally {
                NativeMemory.Free(pixels);
            }
        }

        private static void ConvertRows(BitmapSource source, byte* pixels, int stride, RowConversion convertRow) {
            var width = source.PixelWidth;
            var height = source.PixelHeight;
            using var reader = new GrayConversion.RowReader(source);

            for (var y = 0; y < height; y++) {
                fixed (ushort* row = reader.GetRow(y)) {
                    convertRow(row, pixels + (long)y * stride, width);
                }
            }
        }

        // Without the attribute each row would be a call into unoptimized code for the first frames
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void ConvertGray16Row(ushort* from, byte* to, int width) {
            fixed (byte* levels = gray8Levels.Value) {
                for (var x = 0; x < width; x++) {
                    to[x] = levels[from[x]];
                }
            }
        }

        /// <summary>
        /// Keeps the upper byte of every sample, which is what the Windows imaging component does as well.
        /// </summary>
        // Without the attribute the first frames would run slow, unoptimized vector code
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void ConvertRgb48Row(ushort* from, byte* to, int width) {
            var x = 0;

            if (Ssse3.IsSupported) {
                // The second load starts four samples later, so it ends with the fourth pixel
                var firstTwoPixels = Vector128.Create((byte)5, 3, 1, 0x80, 11, 9, 7, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80);
                var lastTwoPixels = Vector128.Create((byte)0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 9, 7, 5, 0x80, 15, 13, 11, 0x80);
                var opaque = Vector128.Create(0xFF000000).AsByte();

                for (; x <= width - 4; x += 4, from += 12, to += 16) {
                    var first = Ssse3.Shuffle(Vector128.Load((byte*)from), firstTwoPixels);
                    var last = Ssse3.Shuffle(Vector128.Load((byte*)(from + 4)), lastTwoPixels);
                    (first | last | opaque).Store(to);
                }
            }

            for (; x < width; x++, from += 3, to += 4) {
                to[0] = (byte)(from[2] >> 8);
                to[1] = (byte)(from[1] >> 8);
                to[2] = (byte)(from[0] >> 8);
                to[3] = byte.MaxValue;
            }
        }

        /// <summary>
        /// Asks the Windows imaging component once for the 8 bit value of every gray level.
        /// Its conversion is not a plain shift or division and slow for whole frames.
        /// </summary>
        private static byte[] CreateGray8Levels() {
            const int side = 256;
            var gray16 = new ushort[GrayLevels];
            for (var level = 0; level < gray16.Length; level++) {
                gray16[level] = (ushort)level;
            }

            var source = BitmapSource.Create(side, side, 96, 96, PixelFormats.Gray16, null, gray16, side * sizeof(ushort));
            var gray8 = new byte[GrayLevels];
            new FormatConvertedBitmap(source, PixelFormats.Gray8, null, 0).CopyPixels(gray8, side, 0);
            return gray8;
        }
    }
}
