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
using Moq;
using NINA.Sequencer;
using NINA.Sequencer.Container;
using NINA.Sequencer.Logic;
using NINA.Sequencer.SequenceItem.Expressions;
using NINA.Sequencer.SequenceItem.Focuser;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.Trigger.Autofocus;
using NINA.WPF.Base.Utility;
using System.ComponentModel.Composition;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using static NINA.Test.Sequencer.Editing.CoreEditorTestScope;
using Expression = NINA.Sequencer.Logic.Expression;

namespace NINA.Test.Sequencer.Editing {

    /// <summary>
    /// Texts in the sequencer and mini sequencer templates have to follow the expressions they display.
    /// </summary>
    [TestFixture, Apartment(ApartmentState.STA), NonParallelizable]
    public class ExpressionDisplayTextTest {
        private const string IsExpressionAttributeName = "NINA.Sequencer.Generators.IsExpressionAttribute";

        [SetUp]
        [TearDown]
        public void ClearSymbols() {
            UserSymbol.SymbolCache.Clear();
            UserSymbol.ClearUserSymbols();
        }

        [TestCaseSource(nameof(ExpressionEntityTypes))]
        public void DisplayedText_FollowsExpressionEdits(Type type) {
            using var scope = new CoreEditorTestScope();
            ISequenceEntity entity = scope.Create(type);
            scope.Show(entity);
            var staleTexts = new List<string>();

            // Each template needs its own definition. Otherwise it could already show the edited value when it is first rendered.
            foreach ((string templateName, DataTemplate template, string definition) in GetTemplates(type)) {
                scope.Host.ContentTemplate = template;
                Drain();

                foreach ((string name, Expression expression) in GetEditableExpressions(entity)) {
                    expression.Definition = definition;
                    Drain();

                    expression.Definition.Should().Be(definition, $"a control bound to {name} must not replace the expression with its value");

                    staleTexts.AddRange(FindStaleTexts(scope.Host).Select(text => $"{name} in {templateName}: {text}"));
                }
            }

            staleTexts.Should().BeEmpty();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AutofocusAfterHFRIncrease_ShowsEditedAmount(bool mini) {
            using var scope = new CoreEditorTestScope();
            var trigger = (AutofocusAfterHFRIncreaseTrigger)scope.Create(typeof(AutofocusAfterHFRIncreaseTrigger));
            scope.Show(trigger);
            if (mini) {
                scope.Host.ContentTemplate = GetMiniTemplate(typeof(AutofocusAfterHFRIncreaseTrigger));
            }

            Drain();
            GetTexts(scope.Host).Should().Contain("5").And.NotContain("23");

            trigger.AmountExpression.Definition = "23";
            Drain();

            GetTexts(scope.Host).Should().Contain("23").And.NotContain("5");
        }

        [Test]
        public void ClearingOutOfRangeValue_ShowsDefault() {
            using var scope = new CoreEditorTestScope();
            var trigger = (AutofocusAfterHFRIncreaseTrigger)scope.Create(typeof(AutofocusAfterHFRIncreaseTrigger));
            scope.Show(trigger);
            trigger.AmountExpression.Definition = "5000";
            Drain();
            trigger.AmountExpression.Error.Should().NotBeNull();

            trigger.AmountExpression.Definition = "";
            Drain();

            trigger.AmountExpression.Error.Should().BeNull();
            trigger.Amount.Should().Be(5);
            GetTexts(scope.Host).Should().Contain("5").And.NotContain("5000");
        }

        [Test]
        public void MiniTemplate_FollowsReferencedSymbol() {
            using var scope = new CoreEditorTestScope();
            var constant = new GlobalConstant { SymbolBroker = Mock.Of<ISymbolBroker>() };
            constant.Expr = new Expression("7", constant);
            scope.Root.Add(constant);
            constant.Identifier = "exposure";
            var item = (TakeExposure)scope.Create(typeof(TakeExposure));
            item.ExposureTimeExpression.Definition = "exposure * 2";
            scope.Show(item);
            scope.Host.ContentTemplate = GetMiniTemplate(typeof(TakeExposure));
            Drain();
            GetTexts(scope.Host).Should().Contain("14");

            constant.Expr.Definition = "9";
            Drain();

            GetTexts(scope.Host).Should().Contain("18").And.NotContain("14");
        }

        [Test]
        public void MoveFocuserByTemperature_MiniDescriptionFollowsMode() {
            using var scope = new CoreEditorTestScope();
            var item = (MoveFocuserByTemperature)scope.Create(typeof(MoveFocuserByTemperature));
            item.SlopeExpression.Definition = "3";
            item.InterceptExpression.Definition = "8";
            scope.Show(item);
            scope.Host.ContentTemplate = GetMiniTemplate(typeof(MoveFocuserByTemperature));
            Drain();
            GetTexts(scope.Host).Should().Contain("3 * T + 8");

            item.Absolute = false;
            Drain();

            GetTexts(scope.Host).Should().Contain("3 * DeltaT");
        }

        private static IEnumerable<Type> ExpressionEntityTypes() {
            return typeof(ISequenceEntity).Assembly
                .GetTypes()
                .Where(type => !type.IsAbstract && typeof(ISequenceEntity).IsAssignableFrom(type))
                .Where(type => type.GetConstructors().Any(c => c.IsDefined(typeof(ImportingConstructorAttribute))))
                .Where(type => GetExpressionProperties(type).Any())
                .OrderBy(type => type.FullName, StringComparer.Ordinal);
        }

        private static IEnumerable<PropertyInfo> GetExpressionProperties(Type type) {
            return type
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.GetCustomAttributes().Any(a => a.GetType().FullName == IsExpressionAttributeName))
                // Measured while the sequence runs and raised by the trigger itself. There is no editor for it.
                .Where(p => !(type == typeof(AutofocusAfterTemperatureChangeTrigger) && p.Name == nameof(AutofocusAfterTemperatureChangeTrigger.DeltaT)));
        }

        private static IEnumerable<(string Name, Expression Expression)> GetEditableExpressions(ISequenceEntity entity) {
            foreach (PropertyInfo property in GetExpressionProperties(entity.GetType())) {
                var expression = (Expression)entity.GetType().GetProperty($"{property.Name}Expression")!.GetValue(entity)!;
                yield return ($"{entity.GetType().Name}.{property.Name}", expression);
            }

            if (entity is not SequenceContainer container) {
                yield break;
            }

            IEnumerable<ISequenceEntity> children = [
                .. container.GetItemsSnapshot(),
                .. container.GetConditionsSnapshot(),
                .. container.GetTriggersSnapshot()
            ];
            foreach (var expression in children.SelectMany(GetEditableExpressions)) {
                yield return expression;
            }
        }

        private static IEnumerable<(string Name, DataTemplate Template, string Definition)> GetTemplates(Type type) {
            yield return ("sequencer", (DataTemplate)Application.Current.FindResource(new DataTemplateKey(type)), "3 + 4");

            // Entities without a mini template fall back to a generic one that shows no expression values.
            if (GetMiniTemplate(type) is DataTemplate mini) {
                yield return ("mini sequencer", mini, "4 + 5");
            }
        }

        private static DataTemplate? GetMiniTemplate(Type type) {
            return Application.Current.TryFindResource(type.FullName + DataTemplatePostfix.MiniSequence) as DataTemplate;
        }

        private static IEnumerable<string> GetTexts(DependencyObject root) {
            return Descendants<TextBlock>(root).Select(textBlock => textBlock.Text);
        }

        private static IEnumerable<string> FindStaleTexts(DependencyObject root) {
            foreach (TextBlock textBlock in Descendants<TextBlock>(root).ToList()) {
                BindingExpression? binding = BindingOperations.GetBindingExpression(textBlock, TextBlock.TextProperty);
                if (binding == null) {
                    continue;
                }

                string displayed = textBlock.Text;
                binding.UpdateTarget();
                if (textBlock.Text != displayed) {
                    yield return $"'{binding.ParentBinding.Path?.Path}' shows '{displayed}' instead of '{textBlock.Text}'";
                }
            }
        }
    }
}
