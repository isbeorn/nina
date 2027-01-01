#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System.Linq;

namespace NINA.Image.ImageData {

    internal static class ImageMetaDataExtensions {

        /// <summary>
        /// Returns a copy of the generic headers that have a keyword. Plugins fill this list, so it can be missing or contain entries without one.
        /// </summary>
        internal static IGenericMetaDataHeader[] GetValidGenericHeaders(this ImageMetaData metaData) {
            return metaData.GenericHeaders?.Where(header => !string.IsNullOrEmpty(header?.Key)).ToArray() ?? [];
        }
    }
}
