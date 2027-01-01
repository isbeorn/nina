#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using Moq;
using NINA.Core.Model;
using NINA.Sequencer.Container;
using NINA.Sequencer.Logic;
using NINA.Sequencer.SequenceItem.Expressions;
using System;
using System.Threading;

namespace NINA.Test.Sequencer.Logic {
    [TestFixture]
    public class VariableTest {
        private Mock<ISymbolBroker> _symbolBroker;

        [SetUp]
        public void SetUp() {
            _symbolBroker = new Mock<ISymbolBroker>();
            UserSymbol.SymbolCache.Clear();
            UserSymbol.ClearUserSymbols();
        }

        [TearDown]
        public void TearDown() {
            UserSymbol.SymbolCache.Clear();
            UserSymbol.ClearUserSymbols();
        }

        private Variable CreateAttachedVariable(string identifier, string definition = "5") {
            var root = new SequenceRootContainer();
            var variable = new Variable { SymbolBroker = _symbolBroker.Object };
            variable.Expr = new Expression(definition, variable) { SymbolBroker = _symbolBroker.Object };
            variable.OriginalExpr = new Expression(definition, variable) { SymbolBroker = _symbolBroker.Object };
            root.Add(variable);
            variable.Identifier = identifier;
            return variable;
        }

        [Test]
        public void Variable_Validate_WhenExecuted_VolatileExpression_ValueNotChanged() {
            // Arrange: simulate an already-executed Variable whose expression is volatile
            var variable = CreateAttachedVariable("myVar", "5");
            variable.Executed = true;
            variable.Expr.Value = 42.0;    // value was set at execution time
            variable.Expr.Volatile = true; // expression depends on volatile data

            // Act
            variable.Validate();

            // Assert: Validate() must not re-evaluate a volatile expression for an already-executed Variable
            variable.Expr.Value.Should().Be(42.0,
                "Validate() must not change the value of an already-executed Variable");
        }

        [Test]
        public void Variable_Validate_WhenNotExecuted_VolatileExpression_ValueIsReEvaluated() {
            // Arrange: Variable not yet executed; Expr.Value is stale
            var variable = CreateAttachedVariable("myVar", "5");
            // Executed = false by default; AfterParentChanged already set Expr.Error = "Not evaluated"
            variable.Expr.Value = 42.0;    // stale/wrong value
            variable.Expr.Volatile = true;

            // Act
            variable.Validate();

            // Assert: expression IS re-evaluated (definition "5" → 5.0)
            variable.Expr.Value.Should().Be(5.0,
                "Validate() must re-evaluate the expression of an un-executed Variable");
        }

        [Test]
        public async Task Variable_Execute_InvalidExpression_DoesNotMarkVariableExecuted() {
            var variable = CreateAttachedVariable("myVar", "missingSymbol");

            Func<Task> act = () => variable.Execute(default, CancellationToken.None);

            await act.Should().ThrowAsync<SequenceEntityFailedException>()
                .WithMessage("*was invalid*");
            variable.Executed.Should().BeFalse();
        }
    }
}
