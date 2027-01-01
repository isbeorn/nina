#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Core.Utility {
    public static class Retry {
        public static Task Do(Action action, TimeSpan retryInterval, int maxAttemptCount = 3) {
            return Do<bool>(() => {
                action();
                return true;
            }, retryInterval, maxAttemptCount);
        }

        public static async Task<T> Do<T>(Func<T> action, TimeSpan retryInterval, int maxAttemptCount = 3) {
            return await Do(async () => {
                return await Task.FromResult(action());
            }, retryInterval, maxAttemptCount);
        }

        public static Task Do(Func<Task> action, TimeSpan retryInterval, int maxAttemptCount = 3) {
            return Do(async () => {
                await action();
                return true;
            }, retryInterval, maxAttemptCount);
        }

        public static async Task<T> Do<T>(Func<Task<T>> action, TimeSpan retryInterval, int maxAttemptCount = 3) {
            var exceptions = new List<Exception>();

            for (int attempted = 0; attempted < maxAttemptCount; attempted++) {
                try {
                    if (attempted > 0) {
                        await Task.Delay(retryInterval);
                    }
                    return await action();
                } catch (Exception ex) {
                    exceptions.Add(ex);
                }
            }
            throw new AggregateException(exceptions);
        }
    }
}
