#region "copyright"

/*
    Copyright (c) 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NINA.WPF.Base.Behaviors {

    /// <summary>
    /// Once a TabControl template names its content host PART_SelectedContentHost, which UI Automation needs to see
    /// the tab content, WPF also moves the keyboard focus from the old content into the first control of the new one.
    /// A focused combo box there changes its value on arrow keys and mouse wheel, so the focus goes to the tab header instead.
    /// </summary>
    public static class TabFocusBehavior {

        public static readonly DependencyProperty KeepFocusOnHeaderProperty = DependencyProperty.RegisterAttached(
            "KeepFocusOnHeader",
            typeof(bool),
            typeof(TabFocusBehavior),
            new PropertyMetadata(false, OnKeepFocusOnHeaderChanged));

        public static bool GetKeepFocusOnHeader(DependencyObject obj) {
            return (bool)obj.GetValue(KeepFocusOnHeaderProperty);
        }

        public static void SetKeepFocusOnHeader(DependencyObject obj, bool value) {
            obj.SetValue(KeepFocusOnHeaderProperty, value);
        }

        private static void OnKeepFocusOnHeaderChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
            if (d is not TabControl tabControl) {
                return;
            }

            tabControl.PreviewGotKeyboardFocus -= OnPreviewGotKeyboardFocus;

            if ((bool)e.NewValue) {
                tabControl.PreviewGotKeyboardFocus += OnPreviewGotKeyboardFocus;
            }
        }

        private static void OnPreviewGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) {
            TabControl tabControl = (TabControl)sender;

            if (!IsOwnHeader(tabControl, e.NewFocus)) {
                return;
            }

            // TabItem moves the focus on to the content within the same call, after this handler has run.
            // Rejecting that target leaves the focus on the header, as with a template without the content host.
            tabControl.PreviewGotKeyboardFocus -= RejectContentFocus;
            tabControl.PreviewGotKeyboardFocus += RejectContentFocus;
            tabControl.Dispatcher.BeginInvoke(() => tabControl.PreviewGotKeyboardFocus -= RejectContentFocus);
        }

        private static void RejectContentFocus(object sender, KeyboardFocusChangedEventArgs e) {
            if (!IsOwnHeader((TabControl)sender, e.NewFocus)) {
                e.Handled = true;
            }
        }

        private static bool IsOwnHeader(TabControl tabControl, IInputElement element) {
            return element is TabItem item && ItemsControl.ItemsControlFromItemContainer(item) == tabControl;
        }
    }
}
