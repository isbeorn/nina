#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using Newtonsoft.Json;
using NINA.Core.Locale;
using NINA.Core.Model;
using NINA.Core.MyMessageBox;
using NINA.Core.Utility;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Utility;
using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;

namespace NINA.Sequencer {

    public abstract class SequenceEntityINPC : BaseINPC {

        public const string defaultChangeSet = "*";

        public SequenceEntityINPC() {
            PropertyChanged += OnPropertyChanged;
        }

        private static readonly ConcurrentDictionary<(Type Type, string Name), (PropertyInfo Property, bool IsSerialized)> propertyMetadata = new();

        /// <summary>
        /// Used by generated code to announce the value of an expression-backed property.
        /// The value can change without an edit, for example when a referenced variable changes, so it does not mark the sequence as changed.
        /// </summary>
        protected void RaiseExpressionValueChanged(string propertyName) {
            OnPropertyChanged(new ExpressionValueChangedEventArgs(propertyName));
        }

        private sealed class ExpressionValueChangedEventArgs(string propertyName) : PropertyChangedEventArgs(propertyName);

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e) {
            if (e?.PropertyName == null || e is ExpressionValueChangedEventArgs) { return; }
            var key = (Type: GetType(), Name: e.PropertyName);
            if (!propertyMetadata.TryGetValue(key, out var metadata)) {
                var property = key.Type.GetProperty(key.Name);
                if (property == null) { return; }
                metadata = propertyMetadata.GetOrAdd(key, (property, property.IsDefined(typeof(JsonPropertyAttribute), true)));
            }

            if (metadata.IsSerialized) {
                ISequenceRootContainer root = GetSequenceRootContainer();

                if (root != null && !(root.HasChanges?[defaultChangeSet] ?? false)) { 
                    object[] hasChangedSets = metadata.Property.GetCustomAttributes(typeof(NINA.Core.Model.HasChangedSetAttribute), true);
                    if (hasChangedSets.Length > 0) {
                        foreach (object item in hasChangedSets) {
                            HasChangedSetAttribute att = (HasChangedSetAttribute)item;
                            if (root.HasChanges.ContainsKey(att.HasChangedSet)) {
                                root.HasChanges[att.HasChangedSet] = true;
                            } else {
                                root.HasChanges.Add(att.HasChangedSet, true);
                            }
                        }
                    } else {
                        root?.HasChanges?[defaultChangeSet] = true;
                    }
                }
            }
        }


        public virtual ISequenceRootContainer GetSequenceRootContainer() {
            return ItemUtility.GetRootContainer(((ISequenceEntity)this).Parent);
        }
    }
}
