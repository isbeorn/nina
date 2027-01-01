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
using System.ComponentModel.Composition;
using NINA.Sequencer.Logic;

namespace NINA.Sequencer.SequenceItem.Expressions {
    [ExportMetadata("Name", "Lbl_SequenceItem_Symbols_DefineConstant_Name")]
    [ExportMetadata("Description", "Lbl_SequenceItem_Symbols_DefineConstant_Description")]
    [ExportMetadata("Icon", "VariableSVG")]
    [ExportMetadata("Category", "Lbl_SequenceCategory_Symbol")]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]

    public class GlobalConstant : Constant {

        [ImportingConstructor]
        public GlobalConstant() : base() {
            Name = Name;
            Icon = Icon;
        }

        public GlobalConstant(GlobalConstant copyMe) : base() {
            if (copyMe != null) {
                CopyMetaData(copyMe);
                Name = copyMe.Name;
                Icon = copyMe.Icon;
            }
        }

        public override object Clone() {
            GlobalConstant clone = new GlobalConstant(this);
            clone.Identifier = Identifier;
            clone.Expr = new Expression(Expr != null ? Expr.Definition : "", clone.Parent, this);
            return clone;
        }

        public override string ToString() {
            if (Expr != null) {
                return $"Global Constant: {Identifier}, Definition: {Expr.Definition}, Parent: {Parent?.Name}, Expr: {Expr}";
            } else {
                return $"Global Constant: {Identifier}, Parent: {Parent?.Name} Expr: null";
            }
        }
    }
}
