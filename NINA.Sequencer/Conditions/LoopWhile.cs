#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using Newtonsoft.Json;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Validations;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Utility;
using System.Windows.Controls;
using NINA.Core.Model;
using NINA.Sequencer.Generators;
using NINA.Sequencer.Logic;
using NINA.Sequencer.SequenceItem.Expressions;

namespace NINA.Sequencer.Conditions {
    [ExportMetadata("Name", "Lbl_SequenceCondition_LoopWhile_Name")]
    [ExportMetadata("Description", "Loops while the Expression is not false.")]
    [ExportMetadata("Icon", "Pen_NoFill_SVG")]
    [ExportMetadata("Category", "Lbl_SequenceCategory_Condition")]
    [Export(typeof(ISequenceCondition))]
    [JsonObject(MemberSerialization.OptIn)]
    [UsesExpressions(GenerateValidation = true)]

    public partial class LoopWhile : SequenceCondition, IValidatable, ITrueFalse {


        [ImportingConstructor]
        public LoopWhile() {
            ConditionWatchdog = new ConditionWatchdog(InterruptWhenFails, TimeSpan.FromSeconds(5));
        }

        public LoopWhile(LoopWhile copyMe) : this() {
            if (copyMe != null) {
                CopyMetaData(copyMe);
            }
        }

        [IsExpression]
        public partial double Predicate { get; set; }

        public override string ToString() {
            return $"Category: {Category}, Item: {nameof(LoopWhile)}, Predicate: {PredicateExpression.Definition}";
        }

        private bool Debugging = false;

        private void LogInfo(string str) {
            if (Debugging) {
                Logger.Info(str);
            }
        }

        public override bool Check(ISequenceItem previousItem, ISequenceItem nextItem) {

            if (string.IsNullOrEmpty(PredicateExpression.Definition)) {
                Logger.Warning("LoopWhile: Check, Predicate Expression is null or empty, " + PredicateExpression + " (Expression = " + PredicateExpression.Definition + ")");
                throw new SequenceEntityFailedException("LoopWhile, PredicateExpr is null or empty");
            }

            //if (!Symbol.SwitchWeatherConnectionStatusCurrent()) {
            //   Symbol.UpdateSwitchWeatherData();
            //}

            PredicateExpression.Evaluate();
           
            if (PredicateExpression.Error != null) {
                Logger.Warning("LoopWhile: Check, error in PredicateExpression: " + PredicateExpression.Error);
                throw new SequenceEntityFailedException(PredicateExpression.Error);
            } else {
                if (!string.Equals(PredicateExpression.ValueString, "0", StringComparison.OrdinalIgnoreCase)) {
                    Logger.Debug("LoopWhile, Predicate is true, " + PredicateExpression);
                    return true;
                } else {
                    Logger.Debug("LoopWhile, Predicate is false, " + PredicateExpression);
                    return false;
                }
            }
        }

        public override void AfterParentChanged() {
            if (Parent == null) {
                SequenceBlockTeardown();
            } else {
                if (Parent.Status == SequenceEntityStatus.RUNNING) {
                    SequenceBlockInitialize();
                }
            }
            PredicateExpression.Evaluate();
        }

        public override void SequenceBlockTeardown() {
            try { ConditionWatchdog?.Cancel(); } catch { }
        }

        public override void SequenceBlockInitialize() {
            ConditionWatchdog?.Start();
        }

        public IList<string> Switches { get; set; } = null;

        private async Task InterruptWhenFails() {
 
            if (!Check(null, null)) {
                if (this.Parent != null) {
                    if (ItemUtility.IsInRootContainer(Parent) && this.Parent.Status == SequenceEntityStatus.RUNNING && this.Status != SequenceEntityStatus.DISABLED) {
                        Logger.Info("Expression returned false - Interrupting current Instruction Set");
                        await Parent.Interrupt();
                    }
                }
            }
        }

    }
}
