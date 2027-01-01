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
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace NINA.Sequencer.Logic
{
    /// <summary>
    /// Interaction logic for ExprComboControl.xaml
    /// </summary>
    public partial class ExprComboControl : UserControl {
        public ExprComboControl() {
            InitializeComponent();
        }

        public static readonly DependencyProperty ExpProperty =
            DependencyProperty.Register("Exp", typeof(Expression), typeof(ExprComboControl), null);

        public Expression Exp { get; set; }

        public static readonly DependencyProperty ComboProperty =
            DependencyProperty.Register("Combo", typeof(IList<string>), typeof(ExprComboControl), null);

        public IList<string> Combo { get; set; }

        public void ShowConstants(object sender, ToolTipEventArgs e) {
            UserSymbol.ShowSymbols(e);
        }

    }
}
