#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NCalc;
using NCalc.Exceptions;
using NCalc.Handlers;
using Newtonsoft.Json;
using NINA.Core.Locale;
using NINA.Core.Utility;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem.Expressions;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Media;
using static NINA.Sequencer.Logic.UserSymbol;

namespace NINA.Sequencer.Logic {
    [JsonObject(MemberSerialization.OptIn)]
    public class Expression : BaseINPC, IDisposable {

        private static readonly int ONE_YEAR = 365 * 24 * 60 * 60;

        private NCalc.Expression _cachedNCalcExpression = null;
        private bool isEvaluating;
        private double evaluatedValue = double.NaN;

        // An evaluation starts without an error and may find the previous one again. Until it ends only its own thread sees the new error.
        // Another thread would display the missing error and, because an unchanged error is not announced, never correct it.
        private bool isCollecting;
        private string collectedError;
        private bool IsCollecting => isCollecting && Monitor.IsEntered(this);

        // Parameters are NCalc Parameters used in the call to NCalc.Evaluate()
        private Dictionary<string, object> parameters = new Dictionary<string, object>();

        // Resolved are the Symbol's that have been found (from the References)
        private Dictionary<string, UserSymbol> resolved = new Dictionary<string, UserSymbol>();
        // References are the parsed tokens used in the Expr
        private HashSet<string> references = new HashSet<string>();

        public static readonly bool DATE_VALUES_ALLOWED = true;

        public static readonly bool STRING_VALUES_ALLOWED = true;

        public Expression() { }

        public Expression (Expression cloneMe, ISequenceEntity context, Action<Expression> validator = null) {
            Definition = cloneMe.Definition;
            SymbolBroker = Logic.SymbolBroker.Instance;
            Symbol = cloneMe.Symbol;
            Type = cloneMe.Type;
            Range = cloneMe.Range;
            Default = cloneMe.Default;
            AutoValue = cloneMe.AutoValue;
            DefaultString = cloneMe.DefaultString;
            Validator = validator;
            Context = context;
        }

        public Expression(string definition, ISequenceEntity context) {
            Definition = definition;
            Context = context;
            SymbolBroker = Logic.SymbolBroker.Instance;
        }

        public Expression(string definition, ISequenceEntity context, UserSymbol symbol) {
            if (symbol.Expr is Expression expr) {
                DefaultString = expr.DefaultString;
                Default = expr.Default;
            }
            Definition = definition;
            Context = context;
            Symbol = symbol;
            SymbolBroker = Logic.SymbolBroker.Instance;
        }

        public ISequenceEntity Context { get; set; }
        public double Default {
            get => field;
            set {
                field = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(Value));
            }
        } = double.NaN;

        public double AutoValue {
            get => field;
            set {
                field = value;
                RaisePropertyChanged();
            }
        } = double.NaN;

        public bool IsValid {
            get;
            set {
                field = value;
                RaisePropertyChanged();
            }
        } = false;

        public string DefaultString {
            // First things first; this Property is only used if Definition is empty
            get {
                // If this is a String Expression and Definition is empty, use empty string
                // If Definition is otherwise Empty, use DefaultString field (localized or not)
                // Otherwise, use the actual Default value
                try {
                    if (Type == "String" && string.IsNullOrWhiteSpace(Definition)) {
                        return "";
                    } else if ((Value == AutoValue || !IsValid) && !string.IsNullOrWhiteSpace(field)) {
                        if (field.StartsWith("Lbl")) {
                            return $"{Loc.Instance[field]}";
                        } else if (field.StartsWith("{")) {
                            // Don't add braces if already in {curly braces} format
                            return field;
                        } else {
                            return "{" + field + "}";
                        }
                    } else if (double.IsNaN(Default)) {
                        return "--";
                    } else {
                        return "{" + Default.ToString(CultureInfo.InvariantCulture) + "}";
                    }
                } finally {
                }
            }
            set {
                field = value;
                RaisePropertyChanged(nameof(DefaultString));
            }
        }

        [JsonProperty]
        public virtual string Definition {
            get {
                return field;
            }
            set {
                if (value == null) return;
                value = value.Trim();
                IsSyntaxError = false;

                if (value.Length == 0) {
                    lock (this) {
                        ReleaseConsumersNoLock();
                        IsExpression = false;
                        StringValue = null;
                        // Listeners evaluate when the value is announced, so the previous definition and error have to be gone by then.
                        field = value;
                        _cachedNCalcExpression = null;
                        parameters.Clear();
                        references.Clear();
                        Error = null;
                        if (!double.IsNaN(Default)) {
                            Value = Default;
                        } else {
                            Value = Double.NaN;
                        }
                        // The default may lie outside of the range.
                        Error = null;
                        ForceAnnotated = false;
                    }
                    RaisePropertyChanged(nameof(Definition));
                    RaisePropertyChanged(nameof(Error));
                    RaisePropertyChanged(nameof(StringValue));
                    RaisePropertyChanged(nameof(IsAnnotated));
                    RaisePropertyChanged(nameof(DefaultString));
                    return;
                }

                Double result;
                bool definitionChanged = value != field;

                if (definitionChanged && IsExpression) {
                    // The value has changed.  Clear what we had...
                    lock (this) {
                        ReleaseConsumersNoLock();
                        parameters.Clear();
                    }
                }

                field = value;
                _cachedNCalcExpression = null;

                if (Double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out result)) {
                    field = String.Format(CultureInfo.InvariantCulture, "{0:0.#######}", result);
                    Error = null;
                    IsExpression = false;
                    StringValue = null;

                    // Add range check here...
                    if (Range != null) {
                        CheckRange(result);
                    }

                    Value = result;

                    // Notify consumers
                    if (Symbol != null && !String.IsNullOrEmpty(Symbol.Identifier)) {
                        UserSymbol.SymbolDirty(Symbol);
                        Symbol.Validate();
                    } else {
                        // We always want to show the result if not a Symbol
                        //IsExpression = true;
                    }
                    // The following lines make no sense to me; it would capture literally {ddd} where d are digits.
                    // The "should be" would match any double and would be covered by previous clause
                    // Leaving this here temporarily in case something comes to mind
                    //} else if (Regex.IsMatch(value, "{(\\d+)}")) { // Should be /^\d*\.?\d*$/
                    //    IsExpression = false;
                } else {
                    IsExpression = true;

                    // Evaluate just so that we can parse the expression
                    NCalc.Expression e = NCalcExpressionAdapter.Create(value);
                    try {
                        e.Evaluate();
                    } catch (NCalc.Exceptions.NCalcParserException) {
                        // We need to report syntax error
                        lock (this) {
                            ReleaseConsumersNoLock();
                            references.Clear();
                            ClearEvaluatedResultNoLock();
                        }

                        IsSyntaxError = true;
                        Error = Loc.Instance["LblSyntaxError"];

                        if (Symbol != null) {
                            UserSymbol.SymbolDirty(Symbol);
                            Symbol.Validate();
                        }

                        RaisePropertyChanged(nameof(Definition));
                        RaisePropertyChanged(nameof(Value));
                        RaisePropertyChanged(nameof(ValueString));
                        RaisePropertyChanged(nameof(StringValue));
                        RaisePropertyChanged(nameof(IsAnnotated));
                        RaisePropertyChanged(nameof(DefaultString));
                        return;
                    } catch (Exception) {
                        // That's ok, because we just want to find the symbol references
                    }

                    // Find the parameters used
                    references.Clear();

                    foreach (var p in e.GetParameterNames()) {
                        references.Add(p);
                    }

                    // References now holds all of the CV's used in the expression
                    lock (this) {
                        ReleaseConsumersNoLock();
                        parameters.Clear();
                        if (definitionChanged) {
                            ClearEvaluatedResultNoLock();
                        }
                    }
                    Evaluate();
                    if (Symbol != null) {
                        UserSymbol.SymbolDirty(Symbol);
                        Symbol.Validate();
                    }
                }
                RaisePropertyChanged(nameof(Definition));
                RaisePropertyChanged(nameof(Value));
                RaisePropertyChanged(nameof(ValueString));
                RaisePropertyChanged(nameof(StringValue));
                RaisePropertyChanged(nameof(IsExpression));
                RaisePropertyChanged(nameof(IsAnnotated));
                RaisePropertyChanged(nameof(DefaultString));
            }
        } = "";

        public bool Dirty { get; set; }
        public virtual string Error {
            get => IsCollecting ? collectedError : field;
            set {
                if (IsCollecting) {
                    collectedError = value;
                } else if (value != field) {
                    field = value;
                    RaisePropertyChanged(nameof(ValueString));
                    RaisePropertyChanged(nameof(IsExpression));
                    RaisePropertyChanged(nameof(IsAnnotated));
                    RaisePropertyChanged(nameof(Error));
                    RaisePropertyChanged(nameof(StringValue));
                    RaisePropertyChanged(nameof(InfoButtonColor));
                }
            }
        }

        public string ExprErrors {
            get {
                if (Error == null) {
                    return Loc.Instance["NoErrors"];
                } else if (JustWarnings(Error)) {
                    return Error; // string.Format(Loc.Instance["LblWarnings"], Error);
                } else {
                    return Error; // string.Format(Loc.Instance["LblErrors"], Error);
                }
            }
        }

        public bool ForceAnnotated {
            get => field;
            set {
                if (value != field) {
                    field = value;
                    // The evaluation announces its result when it is complete.
                    if (IsCollecting) return;

                    RaisePropertyChanged();
                    RaisePropertyChanged(nameof(IsAnnotated));
                }
            }
        } = false;
        public bool GlobalVolatile { get; set; } = false;
        public bool HasError => !string.IsNullOrEmpty(Error);
        public SolidColorBrush InfoButtonColor {
            get {
                if (Error == null) return new SolidColorBrush(Colors.White);
                return JustWarnings(Error) ?
                    new SolidColorBrush(Colors.Orange) :
                    new SolidColorBrush(Colors.Red);
            }
        }

        public bool IsAnnotated {
            get => IsExpression || ForceAnnotated || Error != null;
        }

        public bool IsExpression { get; set; } = false;
        public bool IsSyntaxError { get; set; } = false;
        public IReadOnlyDictionary<string, object> Parameters {
            get {
                lock (this) {
                    return new Dictionary<string, object>(parameters);
                }
            }
        }
        /// <summary>
        /// Specifies the allowed numeric range for this expression.
        /// 
        /// The array must contain exactly three elements:
        /// 
        ///     Range[0] = Minimum value
        ///     Range[1] = Maximum value
        ///     Range[2] = Boundary flags (encoded as an integer bitmask)
        ///
        /// The boundary flags determine whether the min/max boundaries are
        /// inclusive or exclusive. They use the ExpressionRange flags:
        ///
        ///     ExpressionRange.MIN_EXCLUSIVE = 1   // bit 0
        ///     ExpressionRange.MAX_EXCLUSIVE = 2   // bit 1
        ///
        /// Meaning of Range[2]:
        ///
        ///     0 (binary 00) → Min inclusive, Max inclusive
        ///     1 (binary 01) → Min exclusive, Max inclusive
        ///     2 (binary 10) → Min inclusive, Max exclusive
        ///     3 (binary 11) → Min exclusive, Max exclusive
        ///
        /// Example:
        ///
        ///     Range = new double[] { 0, 10, 3 };
        ///
        /// Means: 0 < value < 10 (both sides exclusive).
        ///
        /// This field is optional; if null, no range checking occurs.
        /// </summary>
#nullable enable annotations
        public double[]? Range { get; set; }
#nullable restore annotations

        public IReadOnlyCollection<string> References {
            get {
                lock (this) {
                    return references.ToArray();
                }
            }
        }
        public IReadOnlyDictionary<string, UserSymbol> Resolved {
            get {
                lock (this) {
                    return new Dictionary<string, UserSymbol>(resolved);
                }
            }
        }
        public string StringValue { get; set; }
        public UserSymbol Symbol { get; set; } = null;
        public ISymbolBroker SymbolBroker { get; set; }
        public string Type { get; set; } = "double";
        public Action<Expression> Validator { get; set; }
        public bool HasEvaluatedResult {
            get {
                lock (this) {
                    return StringValue != null || !double.IsNaN(evaluatedValue);
                }
            }
        }

        internal double EvaluatedValue => evaluatedValue;

        public virtual double Value {
            get {
                if (double.IsNaN(evaluatedValue) && !double.IsNaN(Default)) {
                    return Default;
                }
                return evaluatedValue;
            }
            set {
                if (value != evaluatedValue) {
                    if ("int".Equals(Type)) {
                        if (StringValue != null) {
                            Error = Loc.Instance["LblMustBeInteger"];
                        }
                        bool isTruncated = Definition.Length > 0 && Double.Floor(value) != value;
                        if (isTruncated) {
                            value = Double.Floor(value);
                        }
                        ForceAnnotated = isTruncated;
                        if (!IsCollecting) {
                            RaisePropertyChanged(nameof(IsAnnotated));
                        }
                    }
                    evaluatedValue = value;
                    if (Range != null) {
                        CheckRange((double)value);
                    }
                    if (Validator != null) {
                        Validator(this);
                    }
                    // The evaluation announces its result when it is complete.
                    if (IsCollecting) return;

                    RaisePropertyChanged(nameof(StringValue));
                    RaisePropertyChanged(nameof(Value));
                    RaisePropertyChanged(nameof(ValueString));
                    RaisePropertyChanged(nameof(IsExpression));
                }
            }
        }

        public string ValueString {
            get {
                if (Error != null) return Error;
                if (double.IsNegativeInfinity(Value)) {
                    return StringValue;
                }
                long start = DateTimeOffset.Now.ToUnixTimeSeconds() - ONE_YEAR;
                long end = start + (2 * ONE_YEAR);
                if (DATE_VALUES_ALLOWED && Value > start && Value < end) {
                    var local = CoreUtil.UnixTimeStampToDateTime(Value).ToLocalTime();
                    var today = DateTime.Today;
                    if (local.Date == today.AddDays(1)) {
                        return local.ToShortTimeString() + " " + Loc.Instance["LblTomorrow"];
                    } else if (local.Date == today.AddDays(-1)) {
                        return local.ToShortTimeString() + " " + Loc.Instance["LblYesterday"];
                    } else if (local.Date == today) {
                        return local.ToShortTimeString();
                    } else
                        return local.ToString(CultureInfo.CurrentCulture);
                } else {
                    if ((Value == AutoValue) || (!double.IsNaN(Default) && Value == Default)) {
                        return DefaultString;
                    } else if (Symbol is Variable v && !v.Executed) {
                        return Loc.Instance["LblNotEvaluated"];
                    } else if (double.IsNaN(Value)) {
                        return "";
                    }

                    return Value.ToString(CultureInfo.InvariantCulture);
                }
            }
        }

        public bool Volatile { get; set; } = false;
        private void AddError(string s) {
            if (Error == null) {
                Error = s;
            } else {
                Error = Error + "; " + s;
            }
        }

        private void AddParameter(string reference, object value) {
            parameters.Add(reference, value);
        }

        private void CheckRange(double value) {
            string rangeString = RangeString(value);
            if (rangeString != null) {
                Error = rangeString;
            }
        }

#nullable enable annotations
        public string? RangeString(double? value) {
            if (Range?.Length < 3) { return null; }

            int r = Convert.ToInt32(Range[2], CultureInfo.InvariantCulture);

            bool minExclusive = (r & ExpressionRange.MIN_EXCLUSIVE) == ExpressionRange.MIN_EXCLUSIVE;
            bool maxExclusive = (r & ExpressionRange.MAX_EXCLUSIVE) == ExpressionRange.MAX_EXCLUSIVE;

            double min = Range[0] + (((r & ExpressionRange.MIN_EXCLUSIVE) == ExpressionRange.MIN_EXCLUSIVE) ? 1e-8 : 0);
            double max = Range[1] == 0 ? double.MaxValue : Range[1] - (((r & ExpressionRange.MAX_EXCLUSIVE) == ExpressionRange.MAX_EXCLUSIVE) ? 1e-8 : 0);

            bool outOfRange =
                (value == null) ? true :
                ((minExclusive ? value <= min : value < min) ||
                (maxExclusive ? value >= max : value > max));

            if (!outOfRange) { return null; }

            string msgKey;

            if (Range[1] == 0) {
                if (minExclusive) {
                    msgKey = "Lbl_Expressions_CheckRange_RangeGreaterThan";
                } else {
                    msgKey = "Lbl_Expressions_CheckRange_RangeGreaterThanOrEquals";
                }
            } else if (!minExclusive && !maxExclusive) {
                msgKey = "Lbl_Expressions_CheckRange_RangeInclusiveInclusive";
            } else if (!minExclusive && maxExclusive) {
                msgKey = "Lbl_Expressions_CheckRange_RangeInclusiveExclusive";
            } else if (minExclusive && !maxExclusive) {
                msgKey = "Lbl_Expressions_CheckRange_RangeExclusiveInclusive";
            } else {
                msgKey = "Lbl_Expressions_CheckRange_RangeExclusiveExclusive";
            }
            return string.Format(CultureInfo.InvariantCulture, Loc.Instance[msgKey], Range[0], Range[1]);
        }
#nullable restore annotations
        private void ExtensionFunction(string name, FunctionEventArgs args) {
            try {
                SymbolBroker.InvokeFunction(name, new NCalcSymbolFunctionArguments(args.Parameters), out var result, out var isVolatile);
                args.Result = result;

                if (isVolatile) {
                    // Always check again on validation
                    GlobalVolatile = true;
                }
            } catch (Exception ex) {
                // Any renamed functions in Powerups 3 upgrades will generate log entries every 5 seconds, spamming the log
                // These are very hard to recognize in the upgrader, as they may be buried inside complex Expressions
                // The UI will mark these with a red triangle, i.e. the error isn't buried, it's just not logged over and over
                LogOnce($"Error evaluating function {name}: {ex.Message}");
                throw new NCalcEvaluationException(ex.Message);
            }
        }

        private void Resolve(string reference, UserSymbol sym) {
            parameters.Remove(reference);
            ReleaseConsumerNoLock(reference);
            resolved.Add(reference, sym);
            if (sym.Expr.Error == null) {
                if (sym.Expr.Value == double.NegativeInfinity) {
                    AddParameter(reference, sym.Expr.StringValue);
                } else
                if (!Double.IsNaN(sym.Expr.Value)) {
                    AddParameter(reference, sym.Expr.Value);
                }
            }
        }

        public static bool JustWarnings(string error) {
            string[] errors = error.Split(";");
            bool red = false;
            bool orange = false;
            foreach (string e in errors) {
                // Note "External" not used currently
                if (e.Contains(Loc.Instance["LblNotEvaluated"]) || e.Contains("External")) {
                    orange = true;
                } else {
                    red = true;
                }
            }
            if (orange && !red) return true;
            return false;
        }
        public static void ValidateExpressions(IList<string> issues, params Expression[] exprs) {
            foreach (Expression expr in exprs) {
                expr.Validate();
                if (expr != null && expr.Error != null && !Expression.JustWarnings(expr.Error)) {
                    issues.Add(expr.Error);
                }
            }
        }

        public void Evaluate() {
            Evaluate(false);
        }

        public void Evaluate(bool ignoreRoot) {
            // It's possible that this gets called from multiple threads (e.g., UI thread, Sequencer thread, and Validate thread)
            lock (this) {
                if (isEvaluating) {
                    return;
                }

                isEvaluating = true;
                try {
                    if (!IsExpression && Error == null) {
                        // If there was an error, we still want to validate (it might have failed range validation, for example)
                        return;
                    }
                    if (Definition.Length == 0) {
                        IsExpression = false;
                        RaisePropertyChanged(nameof(Value));
                        RaisePropertyChanged(nameof(ValueString));
                        RaisePropertyChanged(nameof(StringValue));
                        RaisePropertyChanged(nameof(IsExpression));
                        return;
                    }
                    if (Context == null) return;
                    if (!ignoreRoot && !UserSymbol.IsAttachedToRoot(Context)) {
                        return;
                    }

                    var previousResult = (StringValue, Value, ForceAnnotated);
                    string error;
                    collectedError = Error;
                    isCollecting = true;
                    try {
                        EvaluateNoLock();
                        error = Error;
                        if (resolved.Count > 0 && !UserSymbol.IsAttachedToRoot(Context)) {
                            ReleaseSequenceSymbolsNoLock();
                        }
                    } finally {
                        isCollecting = false;
                    }

                    // Listeners read the value again, which evaluates again. An unchanged error has to stay silent or this never ends.
                    bool isKnownError = error != null && error == Error && previousResult.Equals((StringValue, Value, ForceAnnotated));
                    Error = error;
                    if (isKnownError) return;

                    RaisePropertyChanged(nameof(Error));
                    RaisePropertyChanged(nameof(StringValue));
                    RaisePropertyChanged(nameof(ValueString));
                    RaisePropertyChanged(nameof(Value));
                    RaisePropertyChanged(nameof(IsExpression));
                    RaisePropertyChanged(nameof(ForceAnnotated));
                    RaisePropertyChanged(nameof(IsAnnotated));
                } finally {
                    isEvaluating = false;
                }
            }
        }

        private void EvaluateNoLock() {
            if (Volatile || GlobalVolatile) {
                IList<string> volatiles = new List<string>();
                foreach (KeyValuePair<string, UserSymbol> kvp in Resolved) {
                    if (kvp.Value == null || kvp.Value.Expr.GlobalVolatile) {
                        volatiles.Add(kvp.Key);
                    }
                }
                foreach (string key in volatiles) {
                    ReleaseConsumerNoLock(key);
                    parameters.Remove(key);
                }
            }

            Volatile = GlobalVolatile;

            //ImageVolatile = false;

            StringValue = null;

            if (parameters.Count < resolved.Count) {
                parameters.Clear();
                ReleaseConsumersNoLock();
            }

            if (SymbolBroker == null && Context != null) {
                SymbolBroker = Context.SymbolBroker;
            }
            if (SymbolBroker == null && Symbol != null) {
                SymbolBroker = Symbol.SymbolBroker;
            }

            // First, validate References
            foreach (string sRef in References) {
                UserSymbol sym;
                string symReference = sRef;
                // Remember if we have any image data
                //if (!ImageVolatile && symReference.StartsWith("Image_")) {
                //    ImageVolatile = true;
                //}
                bool found = resolved.TryGetValue(symReference, out sym);
                if (!found || sym == null) {
                    // !found -> couldn't find it; sym == null -> it's a DataSymbol
                    if (!found) {
                        sym = FindSymbol(symReference, Symbol?.Parent ?? Context.Parent);
                    }
                    if (sym != null) {
                        // Link Expression to the Symbol
                        Resolve(symReference, sym);
                        sym.AddConsumer(this);
                    } else if (SymbolBroker != null) {
                        found = false;
                        // Try SymbolBroker
                        object val = null;
                        if (!found && SymbolBroker.TryGetValue(symReference, out val)) {
                            // We don't want these resolved, just added to Parameters
                            ReleaseConsumerNoLock(symReference);
                            resolved.Add(symReference, null);
                            parameters.Remove(symReference);
                            AddParameter(symReference, ToExpressionParameterValue(val));
                            Volatile = true;
                        } else if (val is AmbiguousSymbol a) {
                            StringBuilder sb = new StringBuilder("'" + a.Key + "' " + Loc.Instance["LblIsAmbiguous"]);
                            Symbol[] symbols = a.Symbols;
                            for (int i = 0; i < symbols.Length; i++) {
                                sb.Append(" " + symbols[i].Category + Logic.SymbolBroker.QUALIFIED_DELIMITER + symbols[i].Key);
                                if (i < symbols.Length - 1) {
                                    sb.Append("; ");
                                }
                            }

                            ClearEvaluatedResultNoLock();
                            Error = sb.ToString();
                            return;
                        }
                    } else if (Context != null && Context.Parent is not IImmutableContainer) {
                        // This is fine if we're in a SmartExposure, TakeManyExposures, etc.
                        Logger.Warning("SymbolBroker not found in " + Context.Name);
                    }
                }
            }

            NCalc.Expression e;
            if (_cachedNCalcExpression != null) {
                e = _cachedNCalcExpression;
            } else {
                e = NCalcExpressionAdapter.Create(Definition);
                e.EvaluateFunction += ExtensionFunction;
                _cachedNCalcExpression = e;
            }
            e.Parameters.Clear();
            foreach (KeyValuePair<string, object> parameter in parameters) {
                e.Parameters[parameter.Key] = parameter.Value;
            }

            // HasErrors reparses the text, discarding any restored qualified names.
            if (e.LogicalExpression == null && e.HasErrors()) {
                ClearEvaluatedResultNoLock();
                IsSyntaxError = true;
                Error = Loc.Instance["LblSyntaxError"];
                return;
            }

            IsSyntaxError = false;
            Error = null;
            try {
                if (parameters.Count != references.Count) {
                    ClearEvaluatedResultNoLock();
                    foreach (string r in References) {
                        string symReference = r;
                        if (!parameters.ContainsKey(symReference)) {
                            // Not defined or evaluated
                            UserSymbol s = FindSymbol(symReference, Symbol?.Parent ?? Context.Parent);
                            if (s is Variable sv && !sv.Executed) {
                                AddError(Loc.Instance["LblNotEvaluated"] + ": " + r);
                            } else if (s != null && s.Expr?.Error != null) {
                                AddError(s.Expr.Error + ": " + r);
                            } else if (s is Variable svInvalid && !svInvalid.Expr.HasEvaluatedResult) {
                                AddError("Invalid value: " + r);
                                //                           } else if (r.StartsWith("_")) {
                                //                               AddError("Reference: " + r);
                            } else {
                                //                                if (r.StartsWith('$') && ext && validateOnly) {
                                //                                    AddError("External: " + symReference);
                                //                                } else {
                                AddError(Loc.Instance["LblUndefined"] + ": " + r);
                                //                                }
                            }
                        }
                    }
                } else {
                    Error = null;
                    object eval = e.Evaluate();
                    // We got an actual value
                    if (eval is Boolean b) {
                        Value = b ? 1 : 0;
                    } else {
                        try {
                            Value = Convert.ToDouble(eval, CultureInfo.InvariantCulture);
                            // Validate numeric values
                            if (Range != null) {
                                CheckRange(Value);
                            }
                        } catch (Exception) {
                            string str = eval as string;
                            if (STRING_VALUES_ALLOWED) {
                                if (str != null) {
                                    StringValue = str;
                                    Value = double.NegativeInfinity;
                                } else {
                                    ClearEvaluatedResultNoLock();
                                    Error = Loc.Instance["LblSyntaxError"];
                                }
                            } else {
                                // This can't happen as we allow strings.  Don't localize.  But don't delete the if just in case...
                                ClearEvaluatedResultNoLock();
                                Error = (str != null) ? "Strings are now allowed as values" : Loc.Instance["LblSyntaxError"];
                            }
                        }
                    }
                }

            } catch (NCalc.Exceptions.NCalcParameterNotDefinedException ex) {
                ClearEvaluatedResultNoLock();
                Error = Loc.Instance["LblUndefined"] + ": " + ex.ParameterName;
            } catch (NCalc.Exceptions.NCalcEvaluationException ex) {
                ClearEvaluatedResultNoLock();
                Error = ex.Message;
                return;
            } catch (NCalc.Exceptions.NCalcParserException) {
                ClearEvaluatedResultNoLock();
                IsSyntaxError = true;
                Error = Loc.Instance["LblSyntaxError"];
                return;
            } catch (Exception ex) {
                ClearEvaluatedResultNoLock();
                Error = Loc.Instance["LblError"] + ": " + ex.Message;
                Logger.Error("Exception evaluating " + Definition + ": " + ex.Message);
            }
            Dirty = false;
        }

        private static object ToExpressionParameterValue(object value) {
            if (value is DateTime dateTime) {
                return CoreUtil.ToUnixSeconds(dateTime);
            } else if (value is DateTimeOffset dateTimeOffset) {
                return dateTimeOffset.ToUnixTimeSeconds();
            } else if (value is DateOnly dateOnly) {
                return CoreUtil.ToUnixSeconds(dateOnly.ToDateTime(TimeOnly.MinValue));
            } else if (value is TimeOnly timeOnly) {
                return timeOnly.ToTimeSpan().TotalSeconds;
            }

            return value;
        }

        private static HashSet<string> LoggedOnce = new HashSet<string>();
        public static void LogOnce(string message) {
            if (LoggedOnce.Contains(message)) return;
            Logger.Warning(message);
            LoggedOnce.Add(message);
        }

        public void ReferenceRemoved(UserSymbol sym) {
            lock (this) {
                // A definition we use was removed
                foreach (string identifier in resolved.Where(kvp => ReferenceEquals(kvp.Value, sym)).Select(kvp => kvp.Key).ToArray()) {
                    parameters.Remove(identifier);
                    resolved.Remove(identifier);
                }
                sym.RemoveConsumer(this);
                Evaluate();
            }
        }

        public void Refresh() {
            lock (this) {
                parameters.Clear();
                ReleaseConsumersNoLock();
                Evaluate();
            }
        }

        public void RemoveParameter(string identifier) {
            lock (this) {
                parameters.Remove(identifier);
                ReleaseConsumerNoLock(identifier);
                Evaluate();
            }
        }

        public void ReleaseConsumers() {
            lock (this) {
                ReleaseConsumersNoLock();
            }
        }

        public void Dispose() {
            ReleaseConsumers();
        }

        private void ReleaseConsumerNoLock(string identifier) {
            if (resolved.Remove(identifier, out UserSymbol symbol) && symbol != null) {
                symbol.RemoveConsumer(this);
            }
        }

        /// <summary>
        /// Symbols of the sequence must not keep a detached copy alive. After its attachment it resolves them again.
        /// </summary>
        private void ReleaseSequenceSymbolsNoLock() {
            string[] identifiers = resolved
                .Where(kvp => kvp.Value != null && UserSymbol.IsAttachedToRoot(kvp.Value))
                .Select(kvp => kvp.Key)
                .ToArray();

            foreach (string identifier in identifiers) {
                parameters.Remove(identifier);
                ReleaseConsumerNoLock(identifier);
            }
        }

        private void ClearEvaluatedResultNoLock() {
            StringValue = null;
            evaluatedValue = double.NaN;
        }

        private void ReleaseConsumersNoLock() {
            if (resolved.Count > 0) {
                foreach (UserSymbol symbol in resolved.Values.Where(symbol => symbol != null).Distinct()) {
                    symbol.RemoveConsumer(this);
                }
                resolved.Clear();
            }
            parameters.Clear();
        }

        public override string ToString() {
            string id = Symbol != null
        ? (Symbol.Name + ": " + Symbol.Identifier)
        : Context?.Name;

            if (Error != null) {
                return string.Create(
                    CultureInfo.InvariantCulture,
                    $"'{Definition}' in {id}, References: {References.Count}, Error: {Error}"
                );
            } else if (Definition.Length == 0) {
                return string.Create(
                    CultureInfo.InvariantCulture,
                    $"Undefined{(Context != null ? " in " + Context.Name : "")}{(Validator != null ? " (with Validator)" : "")}"
                );
            }

            return string.Create(
                CultureInfo.InvariantCulture,
                $"Expression: {Definition} in {id}, {string.Join(", ", Parameters.Select(a => a.Key + " = " + a.Value))}, Value: {ValueString}"
            );
        }

        public void Validate(IList<string> issues) {
            if (Context == null) {
                return;
            }
            if (Error != null || Volatile) {
                if (Definition != null && Definition.Length == 0 && Value == Default) {
                    Error = null;
                }
                Evaluate(true);
                foreach (KeyValuePair<string, UserSymbol> kvp in Resolved) {
                    if (kvp.Value == null || kvp.Value.Expr.GlobalVolatile) {
                        GlobalVolatile = true;
                    }
                }
            } else if (double.IsNaN(Value) && Definition?.Length > 0) {
                Error = Loc.Instance["LblNotEvaluated"];
            } else if (HasUnresolvedReferences()) {
                // Why would this happen... track down?
                Evaluate();
            } else if (Definition.Length != 0 && Value == Default && Error == null) {
                // This seems very wrong to me; need to figure it out
                Evaluate(true);
            }
        }

        public void Validate() {
            Validate(null);
        }

        private bool HasUnresolvedReferences() {
            lock (this) {
                return resolved.Count != references.Count;
            }
        }
    }
}
