#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Utility;
using NINA.Sequencer.SequenceItem;
using System;
using System.CodeDom;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace NINA.Sequencer.Logic {

    public partial class ExprStepperControl : UserControl {
        public ExprStepperControl() {
            InitializeComponent();
        }

        public static readonly DependencyProperty ExpProperty =
            DependencyProperty.Register("Exp", typeof(Expression), typeof(ExprStepperControl), null);

        public Expression Exp {
            get => (Expression)GetValue(ExpProperty);
            set => SetValue(ExpProperty, value);
        }

        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.Register("Label", typeof(String), typeof(ExprStepperControl), null);
        
        public String Label { get; set; }

        public static readonly DependencyProperty DefaultProperty =
             DependencyProperty.Register("Default", typeof(String), typeof(ExprStepperControl), null);

        public String Default { get; set; }

        public static readonly DependencyProperty UnitProperty =
            DependencyProperty.Register("Unit", typeof(String), typeof(ExprStepperControl), null);

        public String Unit { get; set; }

        public static readonly DependencyProperty MinProperty =
             DependencyProperty.Register("Min", typeof(double), typeof(ExprStepperControl), null);

        public double Min {
            get => (double)GetValue(MinProperty);
            set => SetValue(MinProperty, value);
        }

        public static readonly DependencyProperty MaxProperty =
             DependencyProperty.Register("Max", typeof(double), typeof(ExprStepperControl), null);

        public double Max {
            get => (double)GetValue(MaxProperty);
            set => SetValue(MaxProperty, value);
        }

        public static readonly DependencyProperty StepProperty =
            DependencyProperty.Register("Step", typeof(double), typeof(ExprStepperControl), null);
        public double Step {
            get => (double)GetValue(StepProperty);
            set => SetValue(StepProperty, value);
        }

        public void ShowSymbols(object sender, ToolTipEventArgs e) {
            UserSymbol.ShowSymbols(sender);
            //e.Handled = true;
        }

        public void AddClick(object sender, RoutedEventArgs e) {
            if (Exp.Value + Step <= Max) {
                Editing.SequenceEditContext.StepExpression(this, ExpProperty, (Exp.Value + Step).ToString());
            }
        }

        public void SubtractClick(object sender, RoutedEventArgs e) {
            if (Exp.Value - Step >= Min) {
                Editing.SequenceEditContext.StepExpression(this, ExpProperty, (Exp.Value - Step).ToString());
            }
        }

    }
}

