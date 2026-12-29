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
using NUnit.Framework;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class ThemeBrushThreadTest {

        [Test]
        public void CreateThemeBrushes_BrushesBelongToUiThreadWhenPluginThreadLooksThemUp() {
            using var resources = new PluginViewResources();

            NINA.App.CreateThemeBrushes(Application.Current.Resources);

            var themeBrushes = Application.Current.Resources.MergedDictionaries.Single(x => x.Source?.OriginalString.EndsWith("/Brushes.xaml") == true);
            var keys = themeBrushes.Keys.Cast<object>().ToList();
            var brushes = Task.Run(() => keys.Select(key => (Brush)themeBrushes[key]).ToList()).Result;

            brushes.Should().NotBeEmpty().And.OnlyContain(brush => brush.CheckAccess());
        }
    }
}
