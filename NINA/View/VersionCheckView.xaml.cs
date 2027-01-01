#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.WPF.Base.Behaviors;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace NINA.View {

    /// <summary>
    /// Interaction logic for VersionCheckView.xaml
    /// </summary>
    public partial class VersionCheckView : UserControl {

        public VersionCheckView() {
            InitializeComponent();
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e) {
            if (Window.GetWindow(this) is not { } window) {
                return;
            }

            // A theme message of Windows raises Loaded again
            Loaded -= OnLoaded;
            window.Closed += (_, _) => ReleaseBrowser();
        }

        /// <summary>
        /// The COM object of the browser keeps the whole window alive until it is disposed.
        /// A new changelog must not reach the disposed browser.
        /// </summary>
        private void ReleaseBrowser() {
            BindingOperations.ClearBinding(ChangelogBrowser, BrowserBehavior.HtmlProperty);
            ChangelogBrowser.Dispose();
        }
    }
}