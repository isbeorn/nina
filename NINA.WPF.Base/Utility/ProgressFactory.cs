#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Model;
using NINA.WPF.Base.Interfaces.Mediator;
using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace NINA.Core.Utility {
    public static class ProgressFactory {

        /// <summary>
        /// Instantiates an IProgress on the application dispatcher thread. Invoking this will work
        /// from any thread or task
        /// </summary>
        public static IProgress<ApplicationStatus> Create(IApplicationStatusMediator applicationStatusMediator, string sourceName) {
            var synchronizationContext = Application.Current?.Dispatcher != null
                ? new DispatcherSynchronizationContext(Application.Current.Dispatcher)
                : null;

            if (SynchronizationContext.Current == synchronizationContext) {
                return new Progress<ApplicationStatus>(p => {
                    p.Source = sourceName;
                    applicationStatusMediator.StatusUpdate(p);
                });
            } else {
                IProgress<ApplicationStatus> progressTemp = null;
                synchronizationContext.Send(_ => {
                    progressTemp = new Progress<ApplicationStatus>(p => {
                        p.Source = sourceName;
                        applicationStatusMediator.StatusUpdate(p);
                    });
                }, null);
                return progressTemp;
            }
        }
    }
}
