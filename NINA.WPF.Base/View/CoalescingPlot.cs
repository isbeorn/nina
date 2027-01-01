#region "copyright"

/*
    Copyright (c) 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using OxyPlot.Contrib.Wpf;
using OxyPlot.Wpf;
using System;
using System.Windows;
using System.Windows.Threading;

namespace NINA.WPF.Base.View {

    /// <summary>
    /// A plot that draws once per render pass, no matter how many of its series, axes and annotations changed.
    /// It is not drawn while <see cref="UIElement.IsVisible"/> is false, for example on another tab, but as soon as it is shown again.
    /// Minimizing the window does not change <see cref="UIElement.IsVisible"/>, so the plot is still drawn then.
    /// ActualModel, ToBitmap, SaveBitmap, ToXaml and SaveXaml can return an older state until the next render pass,
    /// and for a hidden plot until it is shown again.
    /// The legend lists only visible series, and clicking on an entry does not hide its series.
    /// </summary>
    public class CoalescingPlot : CachedPlot, IPlot {
        private bool hidden;
        private bool outdated;
        private bool dataOutdated;
        private bool redrawQueued;

        public CoalescingPlot() {
            // WPF looks up implicit styles by the exact type, so styles for Plot have to be requested.
            SetResourceReference(StyleProperty, typeof(Plot));

            IsVisibleChanged += OnIsVisibleChanged;
        }

        void IPlot.ElementAppearanceChanged(object element) {
            QueueRedraw();
        }

        void IPlot.ElementDataChanged(object element) {
            dataOutdated = true;
            QueueRedraw();
        }

        protected override void UpdateModel(bool updateData = true) {
            base.UpdateModel(updateData);

            // A click on a hidden series in the legend would show it without loading its data,
            // and the tracker that opens with the same click fails on a series without data.
            foreach (var legend in ActualModel.Legends) {
                legend.ShowInvisibleSeries = false;
            }
        }

        protected override void RenderOverride() {
            if (hidden) {
                outdated = true;
                return;
            }

            if (outdated) {
                bool updateData = dataOutdated;
                outdated = false;
                dataOutdated = false;
                UpdateModel(updateData);
            }

            base.RenderOverride();
        }

        private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) {
            LayoutUpdated -= OnShown;

            if (!IsVisible) {
                hidden = true;
            } else if (hidden) {
                // Lines are aligned with the pixels of the window, so the plot has to be at its place before it is drawn.
                LayoutUpdated += OnShown;
                InvalidateArrange();
            }
        }

        private void OnShown(object sender, EventArgs e) {
            LayoutUpdated -= OnShown;
            hidden = false;
            RenderIfOutdated();
        }

        private void QueueRedraw() {
            outdated = true;

            if (hidden || redrawQueued) {
                return;
            }

            redrawQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() => {
                redrawQueued = false;
                RenderIfOutdated();
            }));
        }

        private void RenderIfOutdated() {
            if (outdated && !hidden) {
                Render();
            }
        }
    }
}
