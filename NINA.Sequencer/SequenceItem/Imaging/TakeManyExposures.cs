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
using NINA.Profile.Interfaces;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.Trigger;
using NINA.Sequencer.Validations;
using NINA.Equipment.Interfaces.Mediator;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.Sequencer.Utility;
using NINA.Sequencer.Generators;
using NINA.Sequencer.Logic;
using NINA.Core.Utility;

namespace NINA.Sequencer.SequenceItem.Imaging {

    [ExportMetadata("Name", "Lbl_SequenceItem_Imaging_TakeManyExposures_Name")]
    [ExportMetadata("Description", "Lbl_SequenceItem_Imaging_TakeManyExposures_Description")]
    [ExportMetadata("Icon", "CameraSVG")]
    [ExportMetadata("Category", "Lbl_SequenceCategory_Camera")]
    [Export(typeof(ISequenceItem))]
    [Export(typeof(ISequenceContainer))]
    [JsonObject(MemberSerialization.OptIn)]
    [UsesExpressions]
    public partial class TakeManyExposures : SequentialContainer, IImmutableContainer, IValidatable {

        [OnDeserializing]
        public void OnDeserializing(StreamingContext context) {
            this.Items.Clear();
            this.Conditions.Clear();
            this.Triggers.Clear();
        }

        [ImportingConstructor]
        public TakeManyExposures(IProfileService profileService, ICameraMediator cameraMediator, IImagingMediator imagingMediator, IImageSaveMediator imageSaveMediator, IImageHistoryVM imageHistoryVM) :
                this(
                    null,
                    new TakeExposure(profileService, cameraMediator, imagingMediator, imageSaveMediator, imageHistoryVM) { Name = "Take Exposure" },
                    new LoopCondition() { Name = "Loop for Iterations", Iterations = 1 }) {
        }

        private TakeManyExposures(
                TakeManyExposures cloneMe, TakeExposure takeExposure, LoopCondition loopCondition) {
            this.Add(takeExposure);
            this.Add(loopCondition);

            IsExpanded = false;

            if (cloneMe != null) {
                CopyMetaData(cloneMe);
            }
        }

        private InstructionErrorBehavior errorBehavior = InstructionErrorBehavior.ContinueOnError;

        [JsonProperty]
        public override InstructionErrorBehavior ErrorBehavior {
            get => errorBehavior;
            set {
                errorBehavior = value;
                foreach (var item in Items) {
                    item.ErrorBehavior = errorBehavior;
                }
                RaisePropertyChanged();
            }
        }

        [IsExpression(Default = 1, HasValidator = true)]
        public partial int Iterations { get; set; }
        
        partial void IterationsExpressionValidator(Expression expr) {
            if (Conditions.Count > 0) {
                GetLoopCondition().Iterations = (int)expr.Value;
                RaisePropertyChanged("Iterations");
            }
        }


        private int attempts = 1;

        [JsonProperty]
        public override int Attempts {
            get => attempts;
            set {
                if (value > 0) {
                    attempts = value;
                    foreach (var item in Items) {
                        item.Attempts = attempts;
                    }
                    RaisePropertyChanged();
                }
            }
        }

        partial void AfterClone(TakeManyExposures clone) {
            int iterations = Iterations;
            clone.Add((TakeExposure)GetTakeExposure().Clone());
            clone.Add((LoopCondition)GetLoopCondition().Clone());
            clone.IterationsExpression.Validator = clone.IterationsExpressionValidator;
            clone.GetLoopCondition().Iterations = iterations;
            GetLoopCondition().Iterations = iterations;
        }

        private TakeManyExposures(TakeManyExposures cloneMe) {

            IsExpanded = false;

            if (cloneMe != null) {
                CopyMetaData(cloneMe);
            }
        }

        public TakeExposure GetTakeExposure() {
            return Items[0] as TakeExposure;
        }

        public LoopCondition GetLoopCondition() {
            return Conditions[0] as LoopCondition;
        }

        public override void AfterParentChanged() {
            base.AfterParentChanged();
            BackfillIterationsExpressionFromLoopCondition();
            Validate();
        }

        private void BackfillIterationsExpressionFromLoopCondition() {
            LoopCondition loopCondition = GetLoopCondition();
            if (loopCondition == null ||
                    IterationsExpression.Definition.Length > 0 ||
                    loopCondition.Iterations == Iterations) {
                return;
            }

            IterationsExpression.Definition = loopCondition.Iterations.ToString(CultureInfo.InvariantCulture);
        }

        public override bool Validate() {
            var item = GetTakeExposure();
            var valid = item.Validate();


            Issues = new List<string>(item.Issues);
            ValidateOwnExpressions(Issues);

            RaisePropertyChanged(nameof(Issues));
            return valid && Issues.Count == 0;
        }

        public override TimeSpan GetEstimatedDuration() {
            return GetTakeExposure().GetEstimatedDuration();
        }

        public override Task Interrupt() {
            return this.Parent?.Interrupt();
        }
    }
}
