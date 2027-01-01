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
using MdXaml.Plugins;
using Moq;
using NINA.Core.Locale;
using NINA.Core.Utility;
using NINA.Sequencer;
using NINA.Sequencer.Container;
using NINA.Sequencer.Logic;
using NINA.Sequencer.SequenceItem.Expressions;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.Text;

namespace NINA.Test.Sequencer.Logic {
    [TestFixture]
    public class ExpressionTest {
        private Mock<ISequenceEntity> _context;
        private Mock<ISymbolBroker> _symbolBroker;

        [SetUp]
        public void SetUp() {
            _context = new Mock<ISequenceEntity>();
            _symbolBroker = new Mock<ISymbolBroker>();

            _context.SetupGet(c => c.SymbolBroker).Returns(_symbolBroker.Object);
            _context.SetupGet<ISequenceContainer?>(c => c.Parent).Returns((ISequenceContainer?)null);
            _context.SetupGet(c => c.Name).Returns("TestContext");
        }

        private Expression CreateExpression(string definition) {
            var expr = new Expression(definition, _context.Object) {
                SymbolBroker = _symbolBroker.Object
            };
            expr.IsExpression = true;
            return expr;
        }


        [Test]
        public void Validate_ResolvedConstantDoesNotAllocateSymbolSnapshots() {
            var expression = CreateExpression("42");
            expression.Evaluate(ignoreRoot: true);
            expression.Validate();

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) expression.Validate();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            expression.Error.Should().BeNull();
            expression.Value.Should().Be(42);
            allocated.Should().BeLessThan(1024, "checking resolved reference counts must not copy symbol dictionaries");
        }

        [Test]
        public void SymbolSnapshots_RemainIndependentAfterDefinitionChanges() {
            object value = 3.0;
            _symbolBroker.Setup(b => b.TryGetValue("a", out value)).Returns(true);
            var expression = CreateExpression("a + 2");
            expression.Evaluate(ignoreRoot: true);
            var parameters = expression.Parameters;
            var resolved = expression.Resolved;
            var references = expression.References;

            expression.Definition = "";
            expression.Evaluate(ignoreRoot: true);

            expression.Value.Should().Be(double.NaN);
            expression.Parameters.Should().BeEmpty();
            expression.Resolved.Should().BeEmpty();
            expression.References.Should().BeEmpty();
            parameters.Should().Contain("a", 3.0);
            resolved.Should().ContainKey("a");
            references.Should().Equal("a");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReleaseConsumers_WithoutResolvedSymbolsDoesNotAllocate(bool dispose) {
            var expression = CreateExpression("42");
            expression.Evaluate(ignoreRoot: true);
            expression.ReleaseConsumers();

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) {
                if (dispose) expression.Dispose();
                else expression.ReleaseConsumers();
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            TestContext.Progress.WriteLine($"Empty expression cleanup (dispose={dispose}): {allocated:N0} bytes per 1000 calls.");
            allocated.Should().BeLessThan(1024, "releasing an expression with no symbol consumers needs no iterators");
            expression.Parameters.Should().BeEmpty();
            expression.Resolved.Should().BeEmpty();
            expression.Definition.Should().Be("42");
            expression.Value.Should().Be(42, "cleanup must not evaluate or change the expression's result");
        }

        [Test]
        public void Expression_Evaluate_LiteralNumericDefinition_ShouldNotBeExpression_AndKeepValue() {
            // arrange
            var expr = CreateExpression("123.45");

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Value.Should().Be(123.45);
            expr.Error.Should().BeNull();
        }

        [Test]
        public void Expression_Evaluate_EmptyDefinition_ShouldResetToNaN_AndNoError() {
            // arrange
            var expr = CreateExpression("42");
            expr.Definition = ""; // resets state

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Value.Should().Be(double.NaN);
            expr.Error.Should().BeNull();
        }

        [Test]
        public void Expression_Evaluate_SimpleArithmeticExpression_ShouldEvaluateCorrectly() {
            // arrange
            var expr = CreateExpression("1 + 2 * 3");
            expr.IsExpression.Should().BeTrue();

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(7.0);
        }

        [Test]
        public void Expression_Evaluate_BooleanExpression_ShouldMapTrueToOne() {
            // arrange
            var expr = CreateExpression("1 < 2");

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(1.0);
        }

        [Test]
        public void Expression_Evaluate_BooleanExpression_ShouldMapFalseToZero() {
            // arrange
            var expr = CreateExpression("1 > 2");

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(0.0);
        }

        [Test]
        public void Expression_Evaluate_StringExpression_ShouldSetStringValue_AndNegativeInfinityValue() {
            // arrange
            var expr = CreateExpression("\"Hello NINA\"");

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().BeNull();
            expr.StringValue.Should().Be("Hello NINA");
            expr.Value.Should().Be(double.NegativeInfinity);
        }

        [Test]
        public void Expression_Evaluate_ExpressionWithSymbolBrokerParameters_ShouldUseBrokerValues() {
            // arrange
            var expr = CreateExpression("a + b * 2"); // expect 3 + 4 * 2 = 11

            // force parse references
            expr.Definition = "a + b * 2";
            expr.IsExpression.Should().BeTrue();

            object aVal = 3.0;
            _symbolBroker
                .Setup(b => b.TryGetValue("a", out aVal))
                .Returns(true);

            object bVal = 4.0;
            _symbolBroker
                .Setup(b => b.TryGetValue("b", out bVal))
                .Returns(true);

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(11.0);
            expr.Parameters.Keys.Should().Contain(new[] { "a", "b" });
            expr.Volatile.Should().BeTrue("values came from SymbolBroker");
        }

        [Test]
        public void Expression_Evaluate_DateTimeSymbolBrokerParameter_ShouldUseUnixSeconds() {
            // arrange
            DateTime eventTime = new DateTime(2026, 5, 12, 12, 34, 56, DateTimeKind.Utc);
            double expectedUnixSeconds = CoreUtil.ToUnixSeconds(eventTime);
            var expr = CreateExpression("eventTime + 60");

            object eventTimeValue = eventTime;
            _symbolBroker
                .Setup(b => b.TryGetValue("eventTime", out eventTimeValue))
                .Returns(true);

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(expectedUnixSeconds + 60);
            expr.Parameters["eventTime"].Should().Be(expectedUnixSeconds);
            expr.Volatile.Should().BeTrue("values came from SymbolBroker");
        }

        [Test]
        public void Expression_Evaluate_DateOnlySymbolBrokerParameter_ShouldUseUnixSecondsAtMidnight() {
            // arrange
            DateOnly eventDate = new DateOnly(2026, 5, 12);
            double expectedUnixSeconds = CoreUtil.ToUnixSeconds(eventDate.ToDateTime(TimeOnly.MinValue));
            var expr = CreateExpression("eventDate + 86400");

            object eventDateValue = eventDate;
            _symbolBroker
                .Setup(b => b.TryGetValue("eventDate", out eventDateValue))
                .Returns(true);

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(expectedUnixSeconds + 86400);
            expr.Parameters["eventDate"].Should().Be(expectedUnixSeconds);
            expr.Volatile.Should().BeTrue("values came from SymbolBroker");
        }

        [Test]
        public void Expression_Evaluate_TimeOnlySymbolBrokerParameter_ShouldUseSecondsSinceMidnight() {
            // arrange
            TimeOnly timeOnly = new TimeOnly(12, 34, 56);
            double expectedSeconds = timeOnly.ToTimeSpan().TotalSeconds;
            var expr = CreateExpression("TimeOnly + 30");

            object timeOnlyValue = timeOnly;
            _symbolBroker
                .Setup(b => b.TryGetValue("TimeOnly", out timeOnlyValue))
                .Returns(true);

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(expectedSeconds + 30);
            expr.Parameters["TimeOnly"].Should().Be(expectedSeconds);
            expr.Volatile.Should().BeTrue("values came from SymbolBroker");
        }

        [Test]
        public void Expression_Evaluate_ReentrantEvaluationDuringValidator_ShouldNotReevaluate() {
            // arrange
            int brokerReads = 0;

            _symbolBroker
                .Setup(b => b.TryGetValue("volatileValue", out It.Ref<object>.IsAny))
                .Callback((string key, out object value) => {
                    brokerReads++;
                    if (brokerReads > 1) {
                        throw new InvalidOperationException("Expression was reevaluated while already evaluating.");
                    }
                    value = brokerReads;
                })
                .Returns(true);

            Expression expr = new Expression("", _context.Object) {
                SymbolBroker = _symbolBroker.Object,
                IsExpression = true,
                Type = "int"
            };
            expr.Validator = e => e.Evaluate(ignoreRoot: true);

            // act
            expr.Definition = "volatileValue";
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(1);
            brokerReads.Should().Be(1);
        }

        [Test]
        public void Expression_Evaluate_MissingParameter_ShouldProduceUndefinedError() {
            // arrange
            var expr = CreateExpression("a + b");

            expr.Definition = "a + b";

            // only a is provided
            object aVal = 1.0;
            _symbolBroker
                .Setup(b => b.TryGetValue("a", out aVal))
                .Returns(true);

            // no setup for b -> TryGetValue returns false by default

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().NotBeNullOrEmpty();
            expr.Error.Should().Contain(Loc.Instance["LblUndefined"]);
            expr.Error.Should().Contain("b");
        }

        [Test]
        public void Expression_Evaluate_ExecutedVariableWithoutResult_ShouldReportInvalidValueNotUndefined() {
            // arrange
            SequenceRootContainer root = new SequenceRootContainer {
                SymbolBroker = _symbolBroker.Object
            };
            Variable variable = new Variable {
                SymbolBroker = _symbolBroker.Object,
                Expr = new Expression("", root) {
                    SymbolBroker = _symbolBroker.Object
                },
                OriginalExpr = new Expression("1", root) {
                    SymbolBroker = _symbolBroker.Object
                },
                Executed = true
            };
            root.Add(variable);
            variable.Identifier = "target";

            Expression expr = new Expression("target + 1", variable) {
                SymbolBroker = _symbolBroker.Object,
                IsExpression = true
            };

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().Be("Invalid value: target");
            expr.Error.Should().NotContain(Loc.Instance["LblUndefined"]);
        }

        [Test]
        public void Expression_Evaluate_SyntaxError_ShouldSetSyntaxErrorMessage() {
            // arrange
            var expr = CreateExpression("1 +"); // invalid

            // The Definition setter already sets Error/LblSyntaxError on first parse, but we re-check Evaluate
            expr.Definition = "1 +";

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().Be(Loc.Instance["LblSyntaxError"]);
        }

        [Test]
        public void Expression_Evaluate_OutOfRangeValue_ShouldSetRangeError() {
            // arrange
            var expr = CreateExpression("100"); 

            // inclusive [0, 10]
            expr.Range = new[] { 0.0, 10.0, 0.0 };
            expr.Definition = "100";

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().NotBeNullOrEmpty();
            expr.Error.Should().Contain("0");
            expr.Error.Should().Contain("10");
        }

        /// <summary>
        /// Listeners read the value again when a change is announced. Announcing an unchanged error keeps them busy forever.
        /// </summary>
        [TestCase("double", "5000")]
        [TestCase("double", "2500 * 2")]
        [TestCase("int", "5000.5")]
        [TestCase("int", "2500.25 * 2")]
        [TestCase("double", "missing")]
        [TestCase("double", "missing + unknown")]
        [TestCase("double", "1 +")]
        [TestCase("double", "fail(1)")]
        public void Expression_Evaluate_UnchangedError_RaisesNothing(string type, string definition) {
            _symbolBroker
                .Setup(b => b.InvokeFunction("fail", It.IsAny<ISymbolFunctionArguments>(), out It.Ref<object>.IsAny, out It.Ref<bool>.IsAny))
                .Throws(new InvalidOperationException("Boom"));
            var expr = new Expression("", _context.Object) {
                SymbolBroker = _symbolBroker.Object,
                Type = type,
                Range = [1, 1000, 0]
            };
            expr.Definition = definition;
            expr.Evaluate(ignoreRoot: true);
            string error = expr.Error;
            double value = expr.Value;
            var raised = new List<string?>();
            expr.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

            expr.Evaluate(ignoreRoot: true);
            expr.Validate();

            raised.Should().BeEmpty();
            expr.Error.Should().Be(error).And.NotBeNullOrEmpty();
            expr.Value.Should().Be(value);
        }

        /// <summary>
        /// The end of the evaluation does not announce the unchanged error, so a display that missed it in between would stay wrong.
        /// </summary>
        [Test]
        public void Expression_Evaluate_UnchangedError_StaysVisibleToOtherThreads() {
            var errors = new List<string?>();
            var expr = new Expression("", _context.Object) {
                SymbolBroker = _symbolBroker.Object,
                Range = [1, 1000, 0]
            };
            _symbolBroker
                .Setup(b => b.InvokeFunction("measure", It.IsAny<ISymbolFunctionArguments>(), out It.Ref<object>.IsAny, out It.Ref<bool>.IsAny))
                .Callback((string name, ISymbolFunctionArguments args, out object? result, out bool isVolatile) => {
                    result = 5000d;
                    isVolatile = false;
                    var reader = new Thread(() => {
                        errors.Add(expr.Error);
                        errors.Add(expr.ValueString);
                    });
                    reader.Start();
                    reader.Join();
                });
            expr.Definition = "measure(1)";
            expr.Evaluate(ignoreRoot: true);
            string rangeError = expr.RangeString(5000)!;
            expr.Error.Should().Be(rangeError);
            errors.Clear();

            expr.Evaluate(ignoreRoot: true);

            errors.Should().Equal(rangeError, rangeError);
        }

        [Test]
        public void Expression_EditWithSameResult_AnnouncesIsExpression() {
            var expr = new Expression("", _context.Object) {
                SymbolBroker = _symbolBroker.Object,
                Range = [1, 1000, 0],
                Default = 5000
            };
            expr.Definition = "5000";
            string rangeError = expr.RangeString(5000)!;
            expr.Error.Should().Be(rangeError);
            bool isExpression = expr.IsExpression;
            expr.PropertyChanged += (_, e) => {
                if (e.PropertyName == nameof(Expression.IsExpression)) {
                    isExpression = expr.IsExpression;
                }
            };

            expr.Definition = "2500 * 2";
            expr.Evaluate(ignoreRoot: true);

            expr.Error.Should().Be(rangeError);
            isExpression.Should().BeTrue();
        }

        [TestCase("double")]
        [TestCase("int")]
        public void Expression_Evaluate_ChangedResult_IsAnnouncedWithoutIntermediateStates(string type) {
            var expr = new Expression("a", _context.Object) {
                SymbolBroker = _symbolBroker.Object,
                Type = type,
                Range = [1, 1000, 0]
            };
            EvaluateWith(5);
            string rangeError = expr.RangeString(5000)!;
            string undefinedError = $"{Loc.Instance["LblUndefined"]}: a";
            var announced = new List<(double Value, string? Error)>();
            expr.PropertyChanged += (_, e) => {
                if (announced.Count == 0 || !announced[^1].Equals((expr.Value, expr.Error))) {
                    announced.Add((expr.Value, expr.Error));
                }
            };

            EvaluateWith(5000);
            EvaluateWith(2000);
            EvaluateWith(null);
            EvaluateWith(6);

            announced.Should().Equal((5000, rangeError), (2000, rangeError), (double.NaN, undefinedError), (6, null));

            void EvaluateWith(double? value) {
                object? symbolValue = value;
                _symbolBroker.Setup(b => b.TryGetValue("a", out symbolValue)).Returns(value != null);
                expr.Evaluate(ignoreRoot: true);
            }
        }

        [Test]
        public void Expression_Evaluate_UnchangedErrorWithNewDefault_AnnouncesValue() {
            var expr = CreateExpression("missing");
            expr.Default = 5;
            expr.Evaluate(ignoreRoot: true);
            var values = new List<double>();
            expr.PropertyChanged += (_, e) => {
                if (e.PropertyName == nameof(Expression.Value)) {
                    values.Add(expr.Value);
                }
            };

            expr.Default = 7;
            expr.Evaluate(ignoreRoot: true);
            expr.Evaluate(ignoreRoot: true);

            values.Should().Equal(7);
        }

        [Test]
        public void Expression_Evaluate_InRangeValue_ShouldNotProduceRangeError() {
            // arrange
            var expr = CreateExpression("5");
            expr.Range = new[] { 0.0, 10.0, 0.0 };
            expr.Definition = "5";

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Value.Should().Be(5.0);
            expr.Error.Should().BeNull();
        }

        [Test]
        public void Expression_Evaluate_FunctionCallViaSymbolBroker_ShouldSetResult_AndMarkGlobalVolatile() {
            // arrange
            var expr = CreateExpression("myFunc(1)");
            expr.Definition = "myFunc(1)";

            _symbolBroker
                .Setup(b => b.InvokeFunction(
                    "myFunc",
                    It.IsAny<ISymbolFunctionArguments>(),
                    out It.Ref<object>.IsAny,
                    out It.Ref<bool>.IsAny))
                .Callback((string name, ISymbolFunctionArguments args, out object result, out bool isVolatile) => {
                    result = 42.0;
                    isVolatile = true;
                });

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(42.0);
            expr.GlobalVolatile.Should().BeTrue();
        }

        [Test]
        public void Expression_Evaluate_FunctionCallException_ShouldSurfaceErrorMessage() {
            // arrange
            var expr = CreateExpression("failFunc(1)");
            expr.Definition = "failFunc(1)";

            _symbolBroker
                .Setup(b => b.InvokeFunction(
                    "failFunc",
                    It.IsAny<ISymbolFunctionArguments>(),
                    out It.Ref<object>.IsAny,
                    out It.Ref<bool>.IsAny))
                .Callback((string name, ISymbolFunctionArguments args, out object? result, out bool isVolatile) => {
                    result = null;
                    isVolatile = false;
                    throw new InvalidOperationException("Boom");
                });

            // act
            expr.Evaluate(ignoreRoot: true);

            // assert
            expr.Error.Should().Be("Boom");
        }

        [Test]
        public void Expression_Validator_AfterValueAssignment_IsCalled() {
            var validator = new Mock<Action<Expression>>();
            var sut = new Expression();

            sut.Validator = validator.Object;
            sut.Value = 10;

            validator.Verify(v => v(It.Is<Expression>(x => ReferenceEquals(x,sut))), Times.Once);
        }

        [Test]
        // 10 <= Value <= 100
        [TestCase(50, 10, 100, 0, true)]
        [TestCase(10, 10, 100, 0, true)]
        [TestCase(100, 10, 100, 0, true)]
        [TestCase(9.9999, 10, 100, 0, false)]
        [TestCase(100.0001, 10, 100, 0, false)]
        // 10 < Value <= 100
        [TestCase(50, 10, 100, 1, true)]
        [TestCase(10.0001, 10, 100, 1, true)]
        [TestCase(100, 10, 100, 1, true)]
        [TestCase(10, 10, 100, 1, false)]
        [TestCase(100.0001, 10, 100, 1, false)]
        // 10 <= Value < 100
        [TestCase(50, 10, 100, 2, true)]
        [TestCase(99.9999, 10, 100, 2, true)]
        [TestCase(10, 10, 100, 2, true)]
        [TestCase(9.9999, 10, 100, 2, false)]
        [TestCase(100, 10, 100, 2, false)]
        // 10 < Value < 100
        [TestCase(50, 10, 100, 3, true)]
        [TestCase(10.0001, 10, 100, 3, true)]
        [TestCase(99.9999, 10, 100, 3, true)]
        [TestCase(10, 10, 100, 3, false)]
        [TestCase(100, 10, 100, 3, false)]
        // 10 <= Value
        [TestCase(50, 10, 0, 0, true)]
        [TestCase(10, 10, 0, 0, true)]
        [TestCase(9.9999, 10, 0, 0, false)]
        // 10 < Value
        [TestCase(50, 10, 0, 1, true)]
        [TestCase(10.0001, 10, 0, 1, true)]
        [TestCase(10, 10, 0, 1, false)]
        public void Expression_CheckRange_RangeTests(double value, int min, int max, int flag, bool valid) {
            var sut = new Expression();
            sut.Range = new double[] { min, max, flag };

            sut.Value = value;

            if (valid) {
                sut.Error.Should().BeNullOrEmpty();
            } else {
                sut.Error.Should().NotBeNullOrEmpty();
            }
        }

        [Test]
        public void Expression_CheckRange_MinAndMax_OutOfMaxRange_ErrorGenerated() {
            var sut = new Expression();
            sut.Range = new double[] { 0, 10, 0 };

            sut.Value = 20;

            sut.Error.Should().Be(string.Format(
                CultureInfo.InvariantCulture,
                Loc.Instance["Lbl_Expressions_CheckRange_RangeInclusiveInclusive"],
                0, 10));
        }

        [Test]
        public void Expression_CheckRange_MinAndMax_OutOfMinRange_ErrorGenerated() {
            var sut = new Expression();
            sut.Range = new double[] { 10, 20, 0 };

            sut.Value = 5;

            sut.Error.Should().Be(string.Format(
                CultureInfo.InvariantCulture,
                Loc.Instance["Lbl_Expressions_CheckRange_RangeInclusiveInclusive"],
                10, 20));
        }

        [Test]
        public void Expression_CheckRange_MinRange_BelowMinRange_MinInclusive_ErrorGenerated() {
            var sut = new Expression();
            sut.Range = new double[] { 10, 0, 0 };

            sut.Value = 5;

            sut.Error.Should().Be(string.Format(
                CultureInfo.InvariantCulture,
                Loc.Instance["Lbl_Expressions_CheckRange_RangeGreaterThanOrEquals"],
                10));
        }

        [Test]
        public void Expression_CheckRange_MinRange_BelowMinRange_MinExclusive_ErrorGenerated() {
            var sut = new Expression();
            sut.Range = new double[] { 10, 0, 1 };

            sut.Value = 5;

            sut.Error.Should().Be(string.Format(
                CultureInfo.InvariantCulture,
                Loc.Instance["Lbl_Expressions_CheckRange_RangeGreaterThan"],
                10));
        }

        [Test]
        public void Expression_CheckRange_MinMaxRange_MinExclusive_ExactlyMin_ErrorGenerated() {
            var sut = new Expression();
            sut.Range = new double[] { 10, 20, 1 };

            sut.Value = 10;

            sut.Error.Should().Be(string.Format(
                CultureInfo.InvariantCulture,
                Loc.Instance["Lbl_Expressions_CheckRange_RangeExclusiveInclusive"],
                10, 20));
        }

        [Test]
        public void Expression_CheckRange_MinMaxRange_MaxExclusive_ExactlyMax_ErrorGenerated() {
            var sut = new Expression();
            sut.Range = new double[] { 10, 20, 2 };

            sut.Value = 20;

            sut.Error.Should().Be(string.Format(
                CultureInfo.InvariantCulture,
                Loc.Instance["Lbl_Expressions_CheckRange_RangeInclusiveExclusive"],
                10, 20));
        }

        [Test]
        public void Expression_CheckRange_MinMaxRange_MinMaxExclusive_ExactlyMin_ErrorGenerated() {
            var sut = new Expression();
            sut.Range = new double[] { 10, 20, 3 };

            sut.Value = 10;

            sut.Error.Should().Be(string.Format(
                CultureInfo.InvariantCulture,
                Loc.Instance["Lbl_Expressions_CheckRange_RangeExclusiveExclusive"],
                10, 20));
        }

        [Test]
        public void Expression_CheckRange_MinMaxRange_MinMaxExclusive_ExactlyMax_ErrorGenerated() {
            var sut = new Expression();
            sut.Range = new double[] { 10, 20, 3 };

            sut.Value = 20;

            sut.Error.Should().Be(string.Format(
                CultureInfo.InvariantCulture,
                Loc.Instance["Lbl_Expressions_CheckRange_RangeExclusiveExclusive"],
                10, 20));
        }

        [Test]
        public void Expression_CheckDefault_NotDuplicated() {
            var sut = CreateExpression("A + B");
            // Simulate initial set of DefaultString (from generator)
            sut.DefaultString = "20";
            // Subsequent checks should be in one set of brackets
            sut.DefaultString.Should().Be("{20}");
            var sut2 = new Expression(sut, null);
            // Regardless of "cloning"
            sut2.DefaultString.Should().Be("{20}");
        }
        
        [Test]
        public void Expression_CheckDefault_Number() {
            var sut = CreateExpression("A");
            // Simulate initial set of DefaultString (from generator)
            sut.Default = 20;
            // Subsequent checks should be in one set of brackets
            sut.DefaultString.Should().Be("{20}");
            var sut2 = new Expression(sut, null);
            // Regardless of "cloning"
            sut2.DefaultString.Should().Be("{20}");
        }

        /// <summary>
        /// Verifies default display text for empty string expressions, pre-braced defaults, and invalid numeric defaults used by generated properties.
        /// </summary>
        [Test]
        public void Expression_DefaultString_FormatsStringBracedAndInvalidNumericDefaults() {
            var stringExpression = new Expression("", _context.Object) { Type = "String" };
            stringExpression.DefaultString = "ignored";

            stringExpression.DefaultString.Should().BeEmpty();

            var bracedExpression = new Expression("", _context.Object);
            bracedExpression.DefaultString = "{Auto}";

            bracedExpression.DefaultString.Should().Be("{Auto}");

            var noDefaultExpression = new Expression("", _context.Object);

            noDefaultExpression.DefaultString.Should().Be("--");

            var invalidExpression = new Expression("notDefined", _context.Object);
            invalidExpression.Default = 12;
            invalidExpression.DefaultString = "Fallback";

            invalidExpression.DefaultString.Should().Be("{Fallback}");
        }

        /// <summary>
        /// Verifies expression diagnostics distinguish warning-only unresolved variables from hard errors when collecting validation issues.
        /// </summary>
        [Test]
        public void Expression_ValidateExpressions_AddsOnlyHardErrorsToIssues() {
            List<string> issues = new List<string>();
            Expression warning = new Expression("", _context.Object) {
                Error = Loc.Instance["LblNotEvaluated"] + ": pending"
            };
            Expression hardError = new Expression("", _context.Object) {
                Error = Loc.Instance["LblUndefined"] + ": missing"
            };

            Expression.ValidateExpressions(issues, warning, hardError);

            issues.Should().ContainSingle().Which.Should().Contain(Loc.Instance["LblUndefined"]);
        }

        /// <summary>
        /// Verifies expression refresh helpers clear cached parameters and force a fresh broker-backed evaluation.
        /// </summary>
        [Test]
        public void Expression_RefreshRemoveParameterAndReferenceRemoved_ReevaluateBrokerValues() {
            SequenceRootContainer root = new SequenceRootContainer();
            var parent = new SequentialContainer();
            root.Add(parent);
            _context.SetupGet(c => c.Parent).Returns(parent);
            object brokerValue = 2.0;
            _symbolBroker.Setup(b => b.TryGetValue("brokerValue", out brokerValue)).Returns(true);
            Expression sut = CreateExpression("brokerValue + 1");
            sut.Definition = "brokerValue + 1";

            sut.Evaluate(ignoreRoot: true);
            sut.Value.Should().Be(3);

            sut.RemoveParameter("brokerValue");
            sut.Refresh();

            sut.Parameters.Should().ContainKey("brokerValue");
            sut.Value.Should().Be(3);

            var removedSymbol = new NINA.Sequencer.SequenceItem.Expressions.Variable {
                Identifier = "brokerValue",
                Expr = new Expression("1", parent)
            };
            sut.ReferenceRemoved(removedSymbol);

            sut.Resolved.Should().ContainKey("brokerValue");
            sut.Resolved["brokerValue"].Should().BeNull();
        }

        /// <summary>
        /// Verifies expression stringification reports undefined, error, and evaluated states with enough context for diagnostics.
        /// </summary>
        [Test]
        public void Expression_ToString_ReportsUndefinedErrorAndEvaluatedStates() {
            Expression undefined = new Expression("", _context.Object);
            Expression errored = new Expression("missing + 1", _context.Object) {
                Error = "boom"
            };
            Expression evaluated = CreateExpression("1 + 2");
            evaluated.Evaluate(ignoreRoot: true);

            undefined.ToString().Should().Contain("Undefined").And.Contain("TestContext");
            errored.ToString().Should().Contain("boom").And.Contain("missing + 1");
            evaluated.ToString().Should().Contain("Expression: 1 + 2").And.Contain("Value: 3");
        }

        [Test]
        public void Expression_StringToSyntaxError_ClearsEvaluatedStateAndHasEvaluatedResult() {
            Expression expr = CreateExpression("'TEST'");
            expr.Evaluate(ignoreRoot: true);

            expr.Error.Should().BeNull();
            expr.StringValue.Should().Be("TEST");
            expr.Value.Should().Be(double.NegativeInfinity);
            expr.HasEvaluatedResult.Should().BeTrue();

            expr.Definition = "'TEST\nTest'";

            expr.Error.Should().Be(Loc.Instance["LblSyntaxError"]);
            expr.StringValue.Should().BeNull();
            expr.Value.Should().Be(double.NaN);
            expr.HasEvaluatedResult.Should().BeFalse();

            expr.Evaluate(ignoreRoot: true);

            expr.Error.Should().Be(Loc.Instance["LblSyntaxError"]);
            expr.StringValue.Should().BeNull();
            expr.Value.Should().Be(double.NaN);
            expr.HasEvaluatedResult.Should().BeFalse();
        }

        [Test]
        public void Expression_NumericToSyntaxError_ClearsEvaluatedStateAndHasEvaluatedResult() {
            Expression expr = CreateExpression("42");
            expr.Evaluate(ignoreRoot: true);

            expr.Value.Should().Be(42);
            expr.HasEvaluatedResult.Should().BeTrue();

            expr.Definition = "1 +";

            expr.Error.Should().Be(Loc.Instance["LblSyntaxError"]);
            expr.StringValue.Should().BeNull();
            expr.Value.Should().Be(double.NaN);
            expr.HasEvaluatedResult.Should().BeFalse();

            expr.Evaluate(ignoreRoot: true);

            expr.Error.Should().Be(Loc.Instance["LblSyntaxError"]);
            expr.Value.Should().Be(double.NaN);
            expr.HasEvaluatedResult.Should().BeFalse();
        }

        [Test]
        public void Expression_StringToEvaluationErrors_ClearsStaleNegativeInfinity() {
            Expression expr = CreateExpression("'TEST'");
            expr.Evaluate(ignoreRoot: true);

            expr.Definition = "missingVar";
            expr.Evaluate(ignoreRoot: true);

            expr.Error.Should().Contain(Loc.Instance["LblUndefined"]);
            expr.StringValue.Should().BeNull();
            expr.Value.Should().Be(double.NaN);
            expr.HasEvaluatedResult.Should().BeFalse();

            expr.Definition = "'TEST'";
            expr.Evaluate(ignoreRoot: true);
            expr.HasEvaluatedResult.Should().BeTrue();

            _symbolBroker
                .Setup(b => b.InvokeFunction(
                    "failFunc",
                    It.IsAny<ISymbolFunctionArguments>(),
                    out It.Ref<object>.IsAny,
                    out It.Ref<bool>.IsAny))
                .Callback((string name, ISymbolFunctionArguments args, out object? result, out bool isVolatile) => {
                    result = null;
                    isVolatile = false;
                    throw new InvalidOperationException("Boom");
                });

            expr.Definition = "failFunc(1)";
            expr.Evaluate(ignoreRoot: true);

            expr.Error.Should().Be("Boom");
            expr.StringValue.Should().BeNull();
            expr.Value.Should().Be(double.NaN);
            expr.HasEvaluatedResult.Should().BeFalse();

            expr.Definition = "'TEST'";
            expr.Evaluate(ignoreRoot: true);
            expr.HasEvaluatedResult.Should().BeTrue();

            object ambiguous = new AmbiguousSymbol(
                "dup",
                new[] {
                    new Symbol("dup", 1, "CatA", null, Symbol.SymbolType.SYMBOL_NORMAL),
                    new Symbol("dup", 2, "CatB", null, Symbol.SymbolType.SYMBOL_NORMAL)
                });
            _symbolBroker
                .Setup(b => b.TryGetValue("dup", out ambiguous))
                .Returns(false);

            expr.Definition = "dup";
            expr.Evaluate(ignoreRoot: true);

            expr.Error.Should().Contain(Loc.Instance["LblIsAmbiguous"]);
            expr.StringValue.Should().BeNull();
            expr.Value.Should().Be(double.NaN);
            expr.HasEvaluatedResult.Should().BeFalse();
        }

        [Test]
        public void Expression_StringToNumericOrEmpty_ClearsStaleStringValue() {
            Expression expr = CreateExpression("'TEST'");
            expr.Evaluate(ignoreRoot: true);
            expr.StringValue.Should().Be("TEST");

            expr.Definition = "42";

            expr.Error.Should().BeNull();
            expr.StringValue.Should().BeNull();
            expr.Value.Should().Be(42);
            expr.HasEvaluatedResult.Should().BeTrue();

            expr.Definition = "'TEST'";
            expr.Evaluate(ignoreRoot: true);
            expr.StringValue.Should().Be("TEST");

            expr.Definition = "";

            expr.Error.Should().BeNull();
            expr.StringValue.Should().BeNull();
            expr.Value.Should().Be(double.NaN);
            expr.HasEvaluatedResult.Should().BeFalse();
        }

        [Test]
        public void Expression_SyntaxErrorWithDefault_HasEvaluatedResultFalseWhileValueFallsBackToDefault() {
            Expression expr = new Expression("42", _context.Object) {
                SymbolBroker = _symbolBroker.Object,
                Default = 10
            };

            expr.Value.Should().Be(42);
            expr.HasEvaluatedResult.Should().BeTrue();

            expr.Definition = "1 +";

            expr.Error.Should().Be(Loc.Instance["LblSyntaxError"]);
            expr.EvaluatedValue.Should().Be(double.NaN);
            expr.HasEvaluatedResult.Should().BeFalse();
            expr.Value.Should().Be(10);
        }

        [Test]
        public void Expression_RangeError_PreservesEvaluatedNumericValue() {
            Expression expr = CreateExpression("50 + 50");
            expr.Range = new[] { 0.0, 10.0, 0.0 };

            expr.Evaluate(ignoreRoot: true);

            expr.Error.Should().NotBeNullOrEmpty();
            expr.Value.Should().Be(100);
            expr.StringValue.Should().BeNull();
            expr.HasEvaluatedResult.Should().BeTrue();
        }

        [Test]
        public void Expression_IsSyntaxError_ResetsWhenRecoveringToNumericEmptyOrValidExpression() {
            Expression expr = CreateExpression("1 +");

            expr.IsSyntaxError.Should().BeTrue();
            expr.Error.Should().Be(Loc.Instance["LblSyntaxError"]);

            expr.Definition = "42";

            expr.IsSyntaxError.Should().BeFalse();
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(42);

            expr.Definition = "1 +";

            expr.IsSyntaxError.Should().BeTrue();
            expr.Error.Should().Be(Loc.Instance["LblSyntaxError"]);

            expr.Definition = "";

            expr.IsSyntaxError.Should().BeFalse();
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(double.NaN);

            expr.Definition = "1 +";

            expr.IsSyntaxError.Should().BeTrue();

            expr.Definition = "2 + 3";
            expr.Evaluate(ignoreRoot: true);

            expr.IsSyntaxError.Should().BeFalse();
            expr.Error.Should().BeNull();
            expr.Value.Should().Be(5);
        }
    }
}
