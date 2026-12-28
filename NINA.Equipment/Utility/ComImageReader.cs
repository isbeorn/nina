#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using ASCOM;
using ASCOM.Com.DriverAccess;
using ASCOM.Common.DeviceInterfaces;
using NINA.Core.Utility;
using System;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.InteropServices.Marshalling;

namespace NINA.Equipment.Utility {

    /// <summary>
    /// An image that is stored row by row
    /// </summary>
    internal sealed record RowOrderedImage(ushort[] Pixels, int Width, int Height);

    /// <summary>
    /// Reads the image of an ASCOM COM driver. The driver hands it over row by row, but the runtime turns it into an [x, y] array
    /// one element at a time, which NINA then has to turn back. A 32 bit image is copied straight from the driver's array instead.
    /// </summary>
    internal static unsafe class ComImageReader {
        private const uint UserDefaultLocale = 0x0400;
        private const ushort PropertyGet = 2;
        private const int MemberNotFound = unchecked((int)0x80020003);
        private const int DriverThrewException = unchecked((int)0x80020009);

        /// <summary>
        /// Reads a <see cref="RowOrderedImage"/> for a 32 bit image and the array that the runtime creates for any other image.
        /// An error of the driver is thrown, so that it gets into the log.
        /// </summary>
        /// <returns>false when the driver cannot be asked directly, so that the image has to come from the ASCOM library</returns>
        public static bool TryRead(ICameraV4 device, out object image) {
            image = null;
            nint dispatch = GetDispatch(device);
            if (dispatch == 0) {
                return false;
            }

            try {
                return TryReadImageArray(dispatch, out image);
            } finally {
                Marshal.Release(dispatch);
            }
        }

        private static nint GetDispatch(ICameraV4 device) {
            if (device is not Camera camera) {
                return 0;
            }

            try {
                return GetDevice(camera) is DynamicAccess access ? Marshal.GetIDispatchForObject(GetDriver(access)) : 0;
            } catch (Exception ex) {
                Logger.Debug($"The image is read through the ASCOM library, because the driver could not be asked directly: {ex.Message}");
                return 0;
            }
        }

        private static bool TryReadImageArray(nint dispatch, out object value) {
            value = null;
            void** methods = *(void***)dispatch;
            var getIdsOfNames = (delegate* unmanaged[Stdcall]<nint, Guid*, char**, uint, uint, int*, int>)methods[5];
            var invoke = (delegate* unmanaged[Stdcall]<nint, int, Guid*, uint, ushort, DISPPARAMS*, ComVariant*, DriverError*, uint*, int>)methods[6];
            Guid reserved = Guid.Empty;
            int memberId;

            fixed (char* pinnedName = nameof(ICameraV4.ImageArray)) {
                char* name = pinnedName;
                if (getIdsOfNames(dispatch, &reserved, &name, 1, UserDefaultLocale, &memberId) < 0) {
                    return false;
                }
            }

            DISPPARAMS noArguments = default;
            ComVariant image = default;
            DriverError error = default;
            try {
                int result = invoke(dispatch, memberId, &reserved, UserDefaultLocale, PropertyGet, &noArguments, &image, &error, null);
                if (result == MemberNotFound) {
                    return false;
                }

                if (result == DriverThrewException) {
                    throw new TargetInvocationException(CreateException(error));
                }

                Marshal.ThrowExceptionForHR(result, -1);
                value = Convert(ref image);

                return true;
            } finally {
                image.Dispose();
            }
        }

        private static DriverException CreateException(in DriverError error) {
            string source = TakeString(error.Source);
            string description = TakeString(error.Description);
            _ = TakeString(error.HelpFile);

            return new DriverException(description, error.Code) { Source = source };
        }

        private static string TakeString(nint text) {
            if (text == 0) {
                return null;
            }

            string value = Marshal.PtrToStringBSTR(text);
            Marshal.FreeBSTR(text);

            return value;
        }

        internal static object Convert(ref ComVariant image) {
            if (image.VarType == (VarEnum.VT_ARRAY | VarEnum.VT_I4)) {
                RowOrderedImage rows = CopyRows(image.GetRawDataRef<nint>());
                if (rows != null) {
                    return rows;
                }
            }

            fixed (ComVariant* variant = &image) {
                return Marshal.GetObjectForNativeVariant((nint)variant);
            }
        }

        private static RowOrderedImage CopyRows(nint safeArray) {
            // A broken driver can hand over smaller elements than it says. The runtime throws for them
            if (SafeArrayGetDim(safeArray) != 2 || SafeArrayGetElemsize(safeArray) != sizeof(int)) {
                return null;
            }

            // The first dimension is x. It is the one that varies fastest in memory
            long width = GetLength(safeArray, 1);
            long height = GetLength(safeArray, 2);
            if (width < 1 || height < 1 || width * height > Array.MaxLength) {
                return null;
            }

            Marshal.ThrowExceptionForHR(SafeArrayAccessData(safeArray, out void* data));
            try {
                ushort[] pixels = GC.AllocateUninitializedArray<ushort>((int)(width * height));
                Narrow(new ReadOnlySpan<uint>(data, pixels.Length), pixels);

                return new RowOrderedImage(pixels, (int)width, (int)height);
            } finally {
                _ = SafeArrayUnaccessData(safeArray);
            }
        }

        private static long GetLength(nint safeArray, uint dimension) {
            Marshal.ThrowExceptionForHR(SafeArrayGetLBound(safeArray, dimension, out int first));
            Marshal.ThrowExceptionForHR(SafeArrayGetUBound(safeArray, dimension, out int last));

            return (long)last - first + 1;
        }

        /// <summary>
        /// Keeps the low 16 bits of each value
        /// </summary>
        private static void Narrow(ReadOnlySpan<uint> source, Span<ushort> target) {
            ReadOnlySpan<Vector<uint>> sourceVectors = MemoryMarshal.Cast<uint, Vector<uint>>(source);
            Span<Vector<ushort>> targetVectors = MemoryMarshal.Cast<ushort, Vector<ushort>>(target);
            for (int i = 0; i < targetVectors.Length; i++) {
                targetVectors[i] = Vector.Narrow(sourceVectors[2 * i], sourceVectors[2 * i + 1]);
            }

            for (int i = targetVectors.Length * Vector<ushort>.Count; i < target.Length; i++) {
                target[i] = unchecked((ushort)source[i]);
            }
        }

        /// <summary>
        /// EXCEPINFO, which the runtime only declares with managed strings
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct DriverError {
            public ushort ShortCode;
            public ushort Reserved;
            public nint Source;
            public nint Description;
            public nint HelpFile;
            public uint HelpContext;
            public nint ReservedPointer;
            public nint DeferredFillIn;
            public int Code;
        }

        // The ASCOM library does not hand out the driver object. When an update removes one of these members, the call throws and
        // the image is read through the library
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Device")]
        private static extern object GetDevice(ASCOMDevice device);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Device")]
        private static extern object GetDriver(DynamicAccess access);

        [DllImport("oleaut32.dll")]
        private static extern uint SafeArrayGetDim(nint safeArray);

        [DllImport("oleaut32.dll")]
        private static extern uint SafeArrayGetElemsize(nint safeArray);

        [DllImport("oleaut32.dll")]
        private static extern int SafeArrayGetLBound(nint safeArray, uint dimension, out int bound);

        [DllImport("oleaut32.dll")]
        private static extern int SafeArrayGetUBound(nint safeArray, uint dimension, out int bound);

        [DllImport("oleaut32.dll")]
        private static extern int SafeArrayAccessData(nint safeArray, out void* data);

        [DllImport("oleaut32.dll")]
        private static extern int SafeArrayUnaccessData(nint safeArray);
    }
}
