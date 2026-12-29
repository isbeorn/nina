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
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Test.Sequencer.Editing;
using NINA.View.Sequencer;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static NINA.Test.Sequencer.Editing.CoreEditorTestScope;

namespace NINA.Test.Sequencer.View {

    [TestFixture, Apartment(ApartmentState.STA), NonParallelizable]
    public class SequenceViewRowTemplatesTest {

        /// <summary>
        /// The content of a row uses the flat container editors. The row itself must not find them,
        /// otherwise WPF takes them for the template of the row and a container without a template of its own loses its child rows.
        /// </summary>
        [Test]
        public void Rows_ShareTheFlatEditorsAndHideThemFromTheRowItself() {
            using var scope = new CoreEditorTestScope();
            var area = new TargetAreaContainer();
            scope.Root.Add(new StartAreaContainer());
            scope.Root.Add(area);
            scope.Root.Add(new EndAreaContainer());
            var items = new[] { (TakeExposure)scope.Create(typeof(TakeExposure)), (TakeExposure)scope.Create(typeof(TakeExposure)) };
            foreach (var item in items) {
                area.Add(item);
            }

            var view = new SequenceView {
                DataContext = new { Sequencer = new { Items = new[] { scope.Root } }, IsLocked = false, CanDragAndDrop = true }
            };
            scope.Host.Content = view;
            Drain();

            var rows = Descendants<TreeViewItem>(view).Where(row => items.Contains(row.DataContext)).ToArray();
            rows.Should().HaveCount(2);
            Descendants<SequenceBlockView>(view).Should().HaveCount(2);
            var key = new DataTemplateKey(typeof(SequenceContainer));
            var inside = rows.Select(row => ((FrameworkElement)VisualTreeHelper.GetChild(row, 0)).TryFindResource(key)).ToArray();
            inside[0].Should().BeOfType<DataTemplate>();
            inside[1].Should().BeSameAs(inside[0]);
            rows[0].TryFindResource(key).Should().NotBeSameAs(inside[0]);
        }
    }
}
