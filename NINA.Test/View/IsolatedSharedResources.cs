#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.WPF.Base.Utility;

namespace NINA.Test.View {

    /// <summary>
    /// Gives a test its own shared resource dictionaries and with them its own profile service. Theme brushes of earlier
    /// tests stay bound to their profile service until they are collected, so changing the active profile of a service
    /// that several tests use updates all of them.
    /// </summary>
    internal sealed class IsolatedSharedResources : IDisposable {
        private readonly KeyValuePair<Uri, WeakReference>[] previous = SharedResourceDictionary.SharedDictionaries.ToArray();

        public IsolatedSharedResources() {
            SharedResourceDictionary.SharedDictionaries.Clear();
        }

        public void Dispose() {
            SharedResourceDictionary.SharedDictionaries.Clear();

            foreach (var entry in previous) {
                SharedResourceDictionary.SharedDictionaries.Add(entry.Key, entry.Value);
            }
        }
    }
}
