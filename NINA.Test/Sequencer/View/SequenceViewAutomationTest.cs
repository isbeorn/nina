#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using NINA.Sequencer;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.Logic;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.Trigger;
using NINA.Sequencer.Trigger.Autofocus;
using NINA.Sequencer.Trigger.Guider;
using NINA.Sequencer.Validations;
using NINA.Test.Sequencer.Editing;
using NINA.View.Sequencer;
using System.ComponentModel;
using System.Windows.Automation.Peers;
using static NINA.Test.Sequencer.Editing.CoreEditorTestScope;
using Expression = NINA.Sequencer.Logic.Expression;

namespace NINA.Test.Sequencer.View {

    [TestFixture, Apartment(ApartmentState.STA), NonParallelizable]
    public class SequenceViewAutomationTest {

        [SetUp]
        [TearDown]
        public void ClearSymbols() {
            UserSymbol.SymbolCache.Clear();
            UserSymbol.ClearUserSymbols();
        }

        /// <summary>
        /// While a screen reader or another automation client listens, WPF reads the names of the elements after every layout pass.
        /// The names contain expression values. If reading them changes the layout, the editor never comes to rest.
        /// </summary>
        [TestCase(typeof(AutofocusAfterHFRIncreaseTrigger), nameof(AutofocusAfterHFRIncreaseTrigger.AmountExpression), "5000")]
        [TestCase(typeof(AutofocusAfterHFRIncreaseTrigger), nameof(AutofocusAfterHFRIncreaseTrigger.AmountExpression), "missing + unknown")]
        [TestCase(typeof(DitherAfterExposures), nameof(DitherAfterExposures.AfterExposuresExpression), "50.5")]
        [TestCase(typeof(LoopCondition), nameof(LoopCondition.IterationsExpression), "-5")]
        [TestCase(typeof(TakeExposure), nameof(TakeExposure.ExposureTimeExpression), "2500 * 2")]
        public void ReadingNamesOfInvalidEntity_LeavesTheEditorAtRest(Type type, string expressionName, string definition) {
            // Ends the loop of a regression, so that it fails instead of blocking the test run.
            const int readLimit = 50;
            using var scope = new CoreEditorTestScope();
            ISequenceEntity entity = scope.Create(type);
            var expression = (Expression)type.GetProperty(expressionName)!.GetValue(entity)!;
            ShowInEditor(scope, entity);
            expression.Definition = definition;
            ((IValidatable)entity).Validate().Should().BeFalse();
            Drain();

            AutomationPeer window = UIElementAutomationPeer.CreatePeerForElement(scope.Window);
            var raised = new List<string?>();
            expression.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
            ((INotifyPropertyChanged)entity).PropertyChanged += (_, e) => raised.Add(e.PropertyName);
            var names = new List<string>();
            int reads = 0;
            void ReadNames(object? sender, EventArgs e) {
                if (reads < readLimit) {
                    reads++;
                    names = GetNames(window).ToList();
                }
            }

            scope.Window.LayoutUpdated += ReadNames;
            scope.Host.InvalidateMeasure();
            Drain();
            scope.Window.LayoutUpdated -= ReadNames;

            names.Should().Contain(entity.ToString(), "the test has to read the name that contains the value");
            reads.Should().BeInRange(1, readLimit - 1);
            raised.Should().BeEmpty();
            expression.Error.Should().NotBeNull();
        }

        private static void ShowInEditor(CoreEditorTestScope scope, ISequenceEntity entity) {
            var area = new TargetAreaContainer();
            var container = (SequentialContainer)scope.Create(typeof(SequentialContainer));
            scope.Root.Add(new StartAreaContainer());
            scope.Root.Add(area);
            scope.Root.Add(new EndAreaContainer());
            area.Add(container);

            if (entity is ISequenceTrigger trigger) {
                container.Add(trigger);
            } else if (entity is ISequenceCondition condition) {
                container.Add(condition);
            } else {
                container.Add((ISequenceItem)entity);
            }

            scope.Host.Content = new SequenceView {
                DataContext = new { Sequencer = new { Items = new[] { scope.Root } }, IsLocked = false, CanDragAndDrop = true }
            };
            Drain();
        }

        private static IEnumerable<string> GetNames(AutomationPeer peer) {
            yield return peer.GetName();
            foreach (AutomationPeer child in peer.GetChildren() ?? []) {
                foreach (string name in GetNames(child)) {
                    yield return name;
                }
            }
        }
    }
}
