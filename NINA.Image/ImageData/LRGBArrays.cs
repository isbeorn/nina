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

namespace NINA.Image.ImageData {

    public class LRGBArrays {
        private readonly Lock lumLock = new();
        private Lazy<ushort[]> lum;
        private Lazy<ushort[]> red;
        private Lazy<ushort[]> green;
        private Lazy<ushort[]> blue;

        // Null once anybody outside may have the array, because a new one would not have the changes made to it
        private Func<ushort[]> recreateLum;

        public ushort[] Lum {
            get {
                KeepLum();
                return lum.Value;
            }
            set {
                KeepLum();
                lum = new Lazy<ushort[]>(value);
            }
        }

        public ushort[] Red {
            get => red.Value;
            set => red = new Lazy<ushort[]>(value);
        }

        public ushort[] Green {
            get => green.Value;
            set => green = new Lazy<ushort[]>(value);
        }

        public ushort[] Blue {
            get => blue.Value;
            set => blue = new Lazy<ushort[]>(value);
        }

        /// <summary>
        /// The same array as <see cref="Lum"/> for code that neither changes it nor hands it out
        /// </summary>
        internal ushort[] ReadOnlyLum => lum.Value;

        internal bool IsLumCreated => lum.IsValueCreated;

        internal bool AreColorsCreated => red.IsValueCreated || green.IsValueCreated || blue.IsValueCreated;

        public LRGBArrays(ushort[] lum, ushort[] red, ushort[] green, ushort[] blue) {
            Lum = lum;
            Red = red;
            Green = green;
            Blue = blue;
        }

        /// <summary>
        /// Creates the arrays when they are read for the first time. Without a function they are empty.
        /// </summary>
        internal LRGBArrays(Func<ushort[]> createLum, Func<LRGBArrays> createColors) : this([], [], [], []) {
            if (createLum != null) {
                recreateLum = createLum;
                lum = new Lazy<ushort[]>(createLum);
            }

            if (createColors != null) {
                var colors = new Lazy<LRGBArrays>(createColors);
                red = new Lazy<ushort[]>(() => colors.Value.Red);
                green = new Lazy<ushort[]>(() => colors.Value.Green);
                blue = new Lazy<ushort[]>(() => colors.Value.Blue);
            }
        }

        /// <summary>
        /// Takes over a luminance that was created on the way, unless somebody has read or replaced it meanwhile
        /// </summary>
        internal void SetLumIfMissing(ushort[] newLum) {
            lock (lumLock) {
                if (recreateLum != null && !lum.IsValueCreated) {
                    lum = new Lazy<ushort[]>(newLum);
                }
            }
        }

        /// <summary>
        /// Frees the memory of a luminance that only NINA itself has used. It is created again when it is read later.
        /// </summary>
        internal void ReleaseLum() {
            lock (lumLock) {
                if (recreateLum != null) {
                    lum = new Lazy<ushort[]>(recreateLum);
                }
            }
        }

        private void KeepLum() {
            lock (lumLock) {
                recreateLum = null;
            }
        }
    }
}