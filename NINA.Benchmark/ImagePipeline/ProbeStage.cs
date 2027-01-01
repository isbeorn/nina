#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

namespace NINA.Benchmark.ImagePipeline {

    /// <summary>
    /// A measured call into the public API. Prepare and Cleanup run outside the measurement.
    /// </summary>
    internal sealed record ProbeStage(
        string Name,
        Func<Task<object?>> Prepare,
        Func<object?, Task<object?>> Run,
        bool IsFrameLoop = false) {

        public static ProbeStage Create(string name, Func<object?> run) {
            return new ProbeStage(name, () => Task.FromResult<object?>(null), _ => Task.FromResult(run()));
        }

        public static ProbeStage Create<TInput>(string name, Func<Task<TInput>> prepare, Func<TInput, object?> run) {
            return new ProbeStage(name, async () => await prepare(), input => Task.FromResult(run((TInput)input!)));
        }

        public static ProbeStage CreateAsync<TInput, TOutput>(string name, Func<Task<TInput>> prepare, Func<TInput, Task<TOutput>> run) {
            return new ProbeStage(name, async () => await prepare(), async input => await run((TInput)input!));
        }

        public static ProbeStage CreateAsync<TInput, TOutput>(string name, Func<TInput> prepare, Func<TInput, Task<TOutput>> run) {
            return CreateAsync(name, () => Task.FromResult(prepare()), run);
        }

        public bool IsSelected(IReadOnlyCollection<string> filters) {
            return filters.Count == 0 || filters.Any(filter =>
                Name.Equals(filter, StringComparison.OrdinalIgnoreCase)
                || Name.StartsWith(filter + "/", StringComparison.OrdinalIgnoreCase));
        }
    }
}
