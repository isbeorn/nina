#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Utility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NINA.Sequencer.Utility {

    /// <summary>
    /// Finds and creates the entries of one <see cref="ExposureInfo"/> list from any thread.
    /// Every change of the list waits for the UI thread, so no lock is held during a change and
    /// the UI thread can read <see cref="Entries"/> at any time, even in a layout pass.
    /// </summary>
    internal sealed class ExposureInfoLookup {
        private readonly object lockObj = new object();
        private readonly AsyncObservableCollection<ExposureInfo> list;
        private readonly List<ExposureInfo> waitingForList = new List<ExposureInfo>();
        private volatile ExposureInfo[] entries = Array.Empty<ExposureInfo>();

        public ExposureInfoLookup(AsyncObservableCollection<ExposureInfo> list) {
            this.list = list;

            if (list != null) {
                entries = list.ToArray();
                list.CollectionChanged += (_, _) => entries = list.ToArray();
            }
        }

        public IReadOnlyCollection<ExposureInfo> Entries => entries;

        public ExposureInfo GetOrAdd(Func<ExposureInfo, bool> matches, Func<ExposureInfo> create) {
            ExposureInfo entry;
            lock (lockObj) {
                entry = entries.FirstOrDefault(matches) ?? waitingForList.FirstOrDefault(matches);
                if (entry != null) {
                    return entry;
                }

                entry = create();
                waitingForList.Add(entry);
            }

            try {
                list.Add(entry);
            } finally {
                lock (lockObj) {
                    waitingForList.Remove(entry);
                }
            }

            return entry;
        }
    }
}
