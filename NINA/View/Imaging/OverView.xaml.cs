#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using AvalonDock.Controls;
using AvalonDock.Layout;
using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Controls;
using System.Windows.Interop;

namespace NINA.View {

    /// <summary>
    /// Interaction logic for OverView.xaml
    /// </summary>
    public partial class OverView : UserControl {

        public OverView() {
            InitializeComponent();
            dockManager.Unloaded += (_, _) => {
                ReleasePanels(dockManager.Layout.RootPanel);
                ReleaseSides(dockManager.Layout);

                // With a theme message of Windows the dock stays in the main window, where its old auto hide window would stay registered
                ((IKeyboardInputSink)dockManager.AutoHideWindow)?.KeyboardInputSite?.Unregister();
            };
        }

        /// <summary>
        /// AvalonDock creates all panels again on each load, but the previous ones stay subscribed to the layout, which would keep them alive
        /// </summary>
        internal static void ReleasePanels(LayoutPanel root) {
            foreach (var element in root.Descendents().Prepend(root).Cast<LayoutElement>()) {
                ref var handlers = ref PropertyChanged(element);
                handlers = (PropertyChangedEventHandler)Delegate.Combine(handlers?.GetInvocationList().Where(x => x.Target is not Grid).ToArray());

                if (element is LayoutGroupBase group) {
                    ChildrenTreeChanged(group) = null;
                }
            }
        }

        /// <summary>
        /// The same for the tabs of the auto hidden panels at the sides
        /// </summary>
        internal static void ReleaseSides(LayoutRoot layout) {
            foreach (var element in layout.Descendents()) {
                if (element is LayoutAnchorable panel) {
                    Release(ref IsActiveChanged(panel));
                    Release(ref IsSelectedChanged(panel));
                } else if (element is LayoutAnchorGroup group) {
                    Release(ref CollectionChanged(group.Children));
                }
            }
        }

        private static void Release<T>(ref T handlers) where T : Delegate {
            handlers = (T)Delegate.Combine(handlers?.GetInvocationList().Where(x => x.Target is not (LayoutAnchorControl or LayoutAnchorGroupControl)).ToArray());
        }

        [UnsafeAccessor(UnsafeAccessorKind.Field)]
        private static extern ref EventHandler IsActiveChanged(LayoutContent content);

        [UnsafeAccessor(UnsafeAccessorKind.Field)]
        private static extern ref EventHandler IsSelectedChanged(LayoutContent content);

        [UnsafeAccessor(UnsafeAccessorKind.Field)]
        private static extern ref NotifyCollectionChangedEventHandler CollectionChanged(ObservableCollection<LayoutAnchorable> children);

        [UnsafeAccessor(UnsafeAccessorKind.Field)]
        private static extern ref PropertyChangedEventHandler PropertyChanged(LayoutElement element);

        [UnsafeAccessor(UnsafeAccessorKind.Field)]
        private static extern ref EventHandler<ChildrenTreeChangedEventArgs> ChildrenTreeChanged(LayoutGroupBase group);
    }
}