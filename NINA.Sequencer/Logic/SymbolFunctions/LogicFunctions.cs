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
using System.Globalization;
using System.Text;

namespace NINA.Sequencer.Logic.SymbolFunctions {
    public class LogicFunctions : IEnumerable<SymbolFunction> {
        private readonly ISymbolBroker symbolBroker;
        private readonly List<SymbolFunction> _all;

        private static bool AreEqual(object left, object right) {
            if (left == null || right == null) {
                return left == null && right == null;
            }

            if (IsNumeric(left) && IsNumeric(right)) {
                return Convert.ToDouble(left, CultureInfo.InvariantCulture).Equals(Convert.ToDouble(right, CultureInfo.InvariantCulture));
            }

            return Equals(left, right);
        }

        private static bool IsNumeric(object value) {
            return value is byte or sbyte
                or short or ushort
                or int or uint
                or long or ulong
                or float or double
                or decimal;
        }

        public LogicFunctions(ISymbolBroker symbolBroker) {
            this.symbolBroker = symbolBroker;

            _all = [
                new SymbolFunction(
                    key: "In",
                    category: "Logic",
                    description: Loc.Instance["Lbl_SymbolFunction_Logic_In_Description"],
                    usageExample: "in(1 + 1, 1, 2, 3)",
                    implementation: args => {
                        var value = args.Evaluate(0);
                        for (int i = 1; i < args.Count; i++) {
                            if (AreEqual(value, args.Evaluate(i)))
                                return true;
                        }
                        return false;
                    },
                    minArgs: 2, maxArgs: int.MaxValue
                ),

                new SymbolFunction(
                    key: "If",
                    category: "Logic",
                    description: Loc.Instance["Lbl_SymbolFunction_Logic_If_Description"],
                    usageExample: "if(3 % 2 = 1, 'value is true', 'value is false')",
                    implementation: args => {
                        bool condition = Convert.ToBoolean(args.Evaluate(0), CultureInfo.InvariantCulture);
                        return condition
                            ? args.Evaluate(1)
                            : args.Evaluate(2);
                    },
                    minArgs: 3, maxArgs: 3
                ),

                new SymbolFunction(
                    key: "Ifs",
                    category: "Logic",
                    description: Loc.Instance["Lbl_SymbolFunction_Logic_Ifs_Description"],
                    usageExample: "ifs(foo > 50, \"bar\", foo > 75, \"baz\", \"quux\")",
                    implementation: args => {
                        int count = args.Count;

                        if (count < 3)
                            throw new ArgumentException("ifs() requires at least 3 arguments.");

                        for (int i = 0; i < count - 1; i += 2) {
                            bool cond = Convert.ToBoolean(args.Evaluate(i), CultureInfo.InvariantCulture);
                            if (cond)
                                return args.Evaluate(i + 1);
                        }

                        return args.Evaluate(count - 1);
                    },
                    minArgs: 3, maxArgs: int.MaxValue
                ),

                new SymbolFunction(
                    key: "Defined",
                    category: "Logic",
                    description: Loc.Instance["Lbl_SymbolFunction_Logic_Defined_Description"],
                    usageExample: "Defined(\"foo\")",
                    implementation: args => {
                        var str = Convert.ToString(args.Evaluate(0), CultureInfo.InvariantCulture);
                        return symbolBroker.TryGetValue(str, out _);
                    },
                    minArgs: 1,
                    maxArgs: 1,
                    isVolatile: true
                ),

                new SymbolFunction(
                    key: "Not",
                    category: "Logic",
                    description: Loc.Instance["Lbl_SymbolFunction_Logic_Not_Description"],
                    usageExample: "Not(cloudy)",
                    implementation: args => {
                        bool v = Convert.ToBoolean(args.Evaluate(0), CultureInfo.InvariantCulture);
                        return !v;
                    },
                    minArgs: 1,
                    maxArgs: 1
                )
            ];
        }

        public IEnumerator<SymbolFunction> GetEnumerator() => _all.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() {
            return GetEnumerator();
        }
    }
}
