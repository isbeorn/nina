#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Locale;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace NINA.Sequencer.Logic.SymbolFunctions {
    public class UtilityFunctions : IEnumerable<SymbolFunction> {
        private static Random rng = new Random();
        private readonly ISymbolBroker symbolBroker;
        private readonly List<SymbolFunction> _all;

        public UtilityFunctions(ISymbolBroker symbolBroker) {
            this.symbolBroker = symbolBroker;
            _all = [
                new SymbolFunction(
                    key: "Random",
                    category: "Utility",
                    description: Loc.Instance["Lbl_SymbolFunction_Utility_Random_Description"],
                    usageExample: "Random()",
                    implementation: args => rng.NextDouble(),
                    minArgs: 0,
                    maxArgs: 0,
                    isVolatile: true
                )
            ];
        }

        public IEnumerator<SymbolFunction> GetEnumerator() => _all.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() {
            return GetEnumerator();
        }
    }
}
