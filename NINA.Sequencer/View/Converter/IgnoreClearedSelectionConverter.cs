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
using System.Globalization;
using System.Windows.Data;

namespace NINA.View.Sequencer.Converter {

    /// <summary>
    /// Keeps the selected item of the source when a Selector clears its selection because it received a new list.
    /// </summary>
    public class IgnoreClearedSelectionConverter : IValueConverter {

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) {
            return value;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) {
            return value ?? Binding.DoNothing;
        }
    }
}
