#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System.IO;

namespace NINA.Image.RawConverter {

    /// <summary>
    /// Stream over a raw file that NINA itself read or downloaded and does not touch again. A converter can keep the array as RAWData
    /// instead of copying it. Any other array, like one given to the public exposure factory, may be reused by its owner
    /// </summary>
    internal sealed class RawBytesStream : MemoryStream {

        public RawBytesStream(byte[] buffer) : base(buffer) {
            Buffer = buffer;
        }

        public byte[] Buffer { get; }
    }
}
