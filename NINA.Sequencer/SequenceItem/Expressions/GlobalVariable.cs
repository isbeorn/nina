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
using NINA.Sequencer.Container;

namespace NINA.Sequencer.SequenceItem.Expressions {
    [ExportMetadata("Name", "Lbl_SequenceItem_Symbols_DefineVariable_Name")]
    [ExportMetadata("Description", "Lbl_SequenceItem_Symbols_DefineVariable_Description")]
    [ExportMetadata("Icon", "VariableSVG")]
    [ExportMetadata("Category", "Lbl_SequenceCategory_Symbol")]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]

    public class GlobalVariable : Variable {

        [ImportingConstructor]
        public GlobalVariable() : base() {
        }

        public GlobalVariable(GlobalVariable copyMe) : base(copyMe) {
        }

        public GlobalVariable(string id, string def, ISequenceContainer parent) : base(id, def, parent) {
        }

        public override object Clone() {
            GlobalVariable clone = new GlobalVariable(this);
            PreClone(clone);
            return clone;
        }

        public override string ToString() {
            if (Expr != null) {
                return $"Global Variable: {Identifier}, Definition: {Expr.Definition}, Parent: {Parent?.Name}, Expr: {Expr}";

            } else {
                return $"Global Variable: {Identifier}, Parent: {Parent?.Name} Expr: null";
            }
        }
    }
}
