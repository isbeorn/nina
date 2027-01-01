#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using Newtonsoft.Json.Linq;
using System;
using Newtonsoft.Json;

namespace NINA.Sequencer {
    public interface ISequenceEntityUpgrader {
        // Pretty name
        string Name { get; set; }
        // The SequenceUpgradeStages handled (OR'd together)
        SequenceUpgradeStage Stages { get; }
        object Upgrade(SequenceUpgradeContext context, SequenceUpgradeStage stage, object? current);
    }
    public sealed class SequenceUpgradeContext {
        public required JsonSerializer Serializer { get; init; }
        public required Type RequestedType { get; init; }
        public required JObject Json { get; init; }
        public string OriginalTypeString { get; init; }
        public object ExistingValue { get; init; }
        public ISequencerFactory Factory { get; init; }
    }

    [Flags]
    public enum SequenceUpgradeStage {
        BeforeCreate = 1,
        Create = 2,
        AfterCreate = 4,
        AfterPopulate = 8
    }
}
