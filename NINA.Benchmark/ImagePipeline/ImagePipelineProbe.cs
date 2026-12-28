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

namespace NINA.Benchmark.ImagePipeline {

    internal static class ImagePipelineProbe {

        public static void Discard(object? output) {
            switch (output) {
                case SavedFile file:
                    File.Delete(file.Path);
                    break;
                case IReadOnlyDictionary<string, object?> composite:
                    foreach (var value in composite.Values) {
                        Discard(value);
                    }
                    break;
            }
        }
    }
}
