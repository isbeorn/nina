#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Astrometry;
using NINA.Sequencer.Logic;

namespace NINA.Sequencer.Utility {
    internal static class CoordinateExpressionSync {
        internal static void Apply(InputCoordinates input, Expression expression, bool rightAscension,
            ref bool protect, ref double lastRa, ref double lastDec) {
            double evaluatedValue = expression.EvaluatedValue;
            if (expression.Error != null || !double.IsFinite(evaluatedValue) || input?.Coordinates == null) {
                return;
            }

            var current = input.Coordinates;
            if ((rightAscension ? current.RA : current.Dec) == evaluatedValue) {
                lastRa = current.RA;
                lastDec = current.Dec;
                return;
            }

            bool previous = protect;
            protect = true;
            try {
                var value = current.Clone();
                bool negativeZero = input.NegativeDec;
                if (rightAscension) {
                    value.RA = evaluatedValue;
                } else {
                    value.Dec = evaluatedValue;
                }

                input.Coordinates = value;
                if (value.Dec == 0) {
                    input.NegativeDec = negativeZero;
                }
            } finally {
                lastRa = input.Coordinates.RA;
                lastDec = input.Coordinates.Dec;
                protect = previous;
            }
        }
    }
}
