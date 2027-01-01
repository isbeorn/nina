#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Sequencer.Container;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace NINA.View.Sequencer {
    internal class SequenceTreeViewItemStyleSelector : StyleSelector {
        public Style DefaultStyle { get; set; }
        public Style ContainerStyle { get; set; }
        public Style ItemStyle { get; set; }

        public override Style SelectStyle(object item, DependencyObject container) {
            if (item is ISequenceRootContainer || item is StartAreaContainer || item is TargetAreaContainer || item is EndAreaContainer) {
                return DefaultStyle;
            }
            if (item is ISequenceContainer && item is not IImmutableContainer) {
                var template = FindTemplateForData(item, container as FrameworkElement);
                if (template is HierarchicalDataTemplate || template is null) {
                    return ContainerStyle;
                } else {
                    return ItemStyle;
                }                
            } else {
                return ItemStyle;
            }   
        }
        static DataTemplate FindTemplateForData(object data, FrameworkElement scope) {
            if (data == null) return null;
            if (scope == null) return null;

            var key = new DataTemplateKey(data.GetType());
            return scope.TryFindResource(key) as DataTemplate;
        }
    }
}
