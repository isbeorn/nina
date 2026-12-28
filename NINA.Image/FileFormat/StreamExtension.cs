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
using System.IO;

namespace NINA.Image.FileFormat {

    internal static class StreamExtension {

        /// <summary>
        /// Many moderate writes are several times faster than a single one of the size of an image
        /// </summary>
        public static void WriteInParts(this Stream stream, ReadOnlySpan<byte> bytes) {
            const int bytesPerWrite = 1024 * 1024;

            for (int start = 0; start < bytes.Length; start += bytesPerWrite) {
                stream.Write(bytes.Slice(start, Math.Min(bytesPerWrite, bytes.Length - start)));
            }
        }
    }
}
