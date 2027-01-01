#region "copyright"

/*
    Copyright (c) 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using NINA.WPF.Base.View;
using OxyPlot;
using OxyPlot.Wpf;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class CoalescingPlotTest {

        private static readonly Dictionary<string, Action<Chart>> changes = new() {
            ["Add a point"] = chart => chart.Points.Add(new DataPoint(11, 3)),
            ["Clear"] = chart => chart.Points.Clear(),
            ["Replace the points"] = chart => chart.Source.Points = [new DataPoint(0, 5), new DataPoint(20, -5)],
            ["Change the data in place"] = chart => chart.ChangeDataInPlace(),
            ["Change the axis range"] = chart => chart.Plot.Axes[1].Maximum = 40,
            ["Change a series color"] = chart => ((LineSeries)chart.Plot.Series[0]).Color = Colors.Red,
            ["Hide a series"] = chart => chart.HideSeries(1),
            ["Move an annotation"] = chart => ((LineAnnotation)chart.Plot.Annotations[0]).Y = -4,
            ["Change the plot itself"] = chart => chart.Plot.PlotAreaBorderColor = Colors.Blue,
            ["Resize"] = chart => chart.Window.Width = 500,
            ["Zoom"] = chart => chart.Wheel(new ScreenPoint(150, 80), 120),
            ["Pan"] = chart => chart.Drag(OxyMouseButton.Right, new ScreenPoint(150, 80), new ScreenPoint(190, 100)),
            ["Show the tracker"] = chart => chart.Press(OxyMouseButton.Left, chart.PositionOf(chart.Points[1])),
            ["Replace a series"] = chart => chart.Plot.Series[1] = new LineSeries { ItemsSource = new[] { new DataPoint(2, 2), new DataPoint(9, -7) } }
        };

        private static IEnumerable<string> Changes => changes.Keys;

        [Test]
        public void VisiblePlot_SettlesToThePictureOfTheStockPlot([ValueSource(nameof(Changes))] string change) {
            using var stock = new Chart(new Plot());
            using var coalescing = new Chart(new CoalescingPlot());

            foreach (var chart in new[] { stock, coalescing }) {
                byte[] before = chart.Picture();
                changes[change](chart);
                Drain();
                chart.Picture().Should().NotEqual(before, "the change must be visible");
            }

            coalescing.Picture().Should().Equal(stock.Picture());
        }

        [Test]
        public void HiddenPlot_IsUpToDateAsSoonAsItIsShown(
            [ValueSource(nameof(Changes))] string change,
            [Values] Hiding hiding) {
            using var stock = new Chart(new Plot());
            using var coalescing = new Chart(new CoalescingPlot());

            foreach (var chart in new[] { stock, coalescing }) {
                chart.Hide(hiding);
                Drain();
                changes[change](chart);
                Drain();
                chart.Show(hiding);
                chart.Window.UpdateLayout();
            }

            // The stock plot may have been drawn before the layout moved it to its place.
            stock.Plot.InvalidatePlot(false);

            // The dispatcher did not run since the plots are visible again.
            coalescing.Picture().Should().Equal(stock.Picture());
        }

        [Test]
        public void HiddenPlot_IsNotDrawn([Values] Hiding hiding) {
            var plot = new CountingPlot();
            using var chart = new Chart(plot);
            chart.Hide(hiding);
            Drain();
            plot.Draws = 0;

            foreach (string change in Changes) {
                changes[change](chart);
                Drain();
            }

            plot.InvalidateFlag++;
            plot.Draws.Should().Be(0);

            chart.Show(hiding);
            plot.Draws.Should().BePositive();
        }

        [Test]
        public void ChangesOfTheSamePass_AreDrawnOnce() {
            var plot = new CountingPlot();
            using var chart = new Chart(plot);
            plot.Draws = 0;

            for (int i = 0; i < 20; i++) {
                chart.Points.Add(new DataPoint(11 + i, i));
                chart.Plot.Axes[1].Maximum = 20 + i;
            }

            plot.Draws.Should().Be(0);
            Drain();
            plot.Draws.Should().Be(1);

            Drain();
            plot.Draws.Should().Be(1, "nothing changed since the last pass");
        }

        [Test]
        public void ResizeBeforeThePass_DrawsTheLatestState() {
            using var stock = new Chart(new Plot());
            using var coalescing = new Chart(new CoalescingPlot());

            foreach (var chart in new[] { stock, coalescing }) {
                chart.Points.Add(new DataPoint(12, 6));
                chart.Window.Width = 500;
                chart.Window.UpdateLayout();
            }

            coalescing.Picture().Should().Equal(stock.Picture());
        }

        [Test]
        public void ClickOnTheLegend_KeepsHiddenSeriesHidden() {
            using var chart = new Chart(new CoalescingPlot());
            chart.Plot.Series.Add(new LineSeries { Title = "Hidden", ItemsSource = new[] { new DataPoint(1, 1) }, Visibility = Visibility.Collapsed });
            Drain();

            var legend = chart.Plot.ActualModel.Legends.Single();
            legend.LegendArea.Height.Should().BePositive();

            // Only the titles react to clicks. They start next to the line symbols.
            double titles = legend.LegendArea.Left + legend.LegendPadding + legend.LegendSymbolLength + legend.LegendSymbolMargin + 5;

            // The hidden series would be the last entry.
            for (double y = legend.LegendArea.Bottom; y >= legend.LegendArea.Top; y -= 4) {
                var position = new ScreenPoint(titles, y);
                chart.Drag(OxyMouseButton.Left, position, position);

                chart.Plot.ActualModel.Series.Select(series => series.IsVisible).Should().Equal(true, true, true, false);
            }
        }

        [Test]
        public void PlotThatIsNeverShown_DrawsLikeTheStockPlot() {
            using var stock = new Chart(new Plot(), show: false);
            using var coalescing = new Chart(new CoalescingPlot(), show: false);

            foreach (var chart in new[] { stock, coalescing }) {
                chart.Points.Add(new DataPoint(12, 6));
                chart.Tabs.Measure(new Size(400, 300));
                chart.Tabs.Arrange(new Rect(0, 0, 400, 300));
                chart.Tabs.UpdateLayout();
                Drain();
                chart.Points.Add(new DataPoint(14, -6));
                Drain();
                chart.Plot.InvalidatePlot(false);
            }

            coalescing.Picture().Should().Equal(stock.Picture());
        }

        [Test]
        public void ImplicitPlotStyle_AppliesToTheSubclass() {
            using var chart = new Chart(new CoalescingPlot(), show: false);
            chart.Window.Resources[typeof(Plot)] = new Style(typeof(Plot)) {
                Setters = { new Setter(FrameworkElement.TagProperty, "plot style") }
            };

            chart.Window.Show();

            chart.Plot.Tag.Should().Be("plot style");
        }

        [Test]
        public void UnloadedPlot_IsNotKeptAlive() {
            var points = new ObservableCollection<DataPoint> { new(1, 1) };
            WeakReference plot = ShowAndUnload(points);

            points.Add(new DataPoint(2, 2));
            for (int i = 0; i < 10 && plot.IsAlive; i++) {
                Drain();
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            plot.IsAlive.Should().BeFalse();
            GC.KeepAlive(points);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference ShowAndUnload(ObservableCollection<DataPoint> points) {
            using var chart = new Chart(new CoalescingPlot());
            chart.Source.Points = points;
            Drain();
            chart.Hide(Hiding.OtherTab);
            points.Add(new DataPoint(3, 3));
            chart.Tabs.Items.Clear();
            return new WeakReference(chart.Plot);
        }

        private static void Drain() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

        public enum Hiding {
            OtherTab,
            Collapsed,
            Moved,
            HiddenWindow
        }

        private sealed class CountingPlot : CoalescingPlot {
            public int Draws { get; set; }

            protected override double UpdateDpi() {
                Draws++;
                return base.UpdateDpi();
            }
        }

        private sealed class PointSource : DependencyObject {
            public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
                nameof(Points), typeof(ObservableCollection<DataPoint>), typeof(PointSource));

            public ObservableCollection<DataPoint> Points {
                get => (ObservableCollection<DataPoint>)GetValue(PointsProperty);
                set => SetValue(PointsProperty, value);
            }
        }

        private sealed class Chart : IDisposable {
            private readonly TabItem tab;
            private readonly List<DataPoint> silentPoints = [new(0, -8), new(5, -8), new(10, -8)];

            public Chart(Plot plot, bool show = true) {
                Plot = plot;
                Source.Points = new(Enumerable.Range(0, 11).Select(x => new DataPoint(x, 8 * Math.Sin(x))));

                plot.Background = Brushes.White;
                plot.Axes.Add(new LinearAxis { Position = OxyPlot.Axes.AxisPosition.Bottom });
                plot.Axes.Add(new LinearAxis { Position = OxyPlot.Axes.AxisPosition.Left, Minimum = -10, Maximum = 10 });
                plot.Series.Add(new LineSeries { Title = "Line", MarkerType = MarkerType.Circle });
                plot.Series.Add(new LinearBarSeries { Title = "Bars", BarWidth = 3 });
                plot.Annotations.Add(new LineAnnotation { Type = OxyPlot.Annotations.LineAnnotationType.Horizontal, Y = 4, Text = "Limit" });
                plot.Legends.Add(new Legend());

                // The stock plot reads the data of a new series only with the next data change, here with the bindings below.
                plot.Series.Add(new LineSeries { Title = "Without notifications", ItemsSource = silentPoints });

                foreach (Series series in plot.Series.Take(2)) {
                    BindingOperations.SetBinding(series, ItemsControl.ItemsSourceProperty, new Binding(nameof(PointSource.Points)) { Source = Source });
                }

                tab = new TabItem { Content = plot };
                Tabs = new TabControl { Items = { tab, new TabItem { Content = new TextBlock() } } };
                Window = new Window {
                    Width = 400,
                    Height = 300,
                    Left = -32000,
                    Top = -32000,
                    ShowActivated = false,
                    ShowInTaskbar = false,
                    WindowStyle = WindowStyle.None,
                    Content = Tabs
                };

                if (show) {
                    Window.Show();
                    Drain();
                }
            }

            public Plot Plot { get; }

            public PointSource Source { get; } = new();

            public ObservableCollection<DataPoint> Points => Source.Points;

            public TabControl Tabs { get; }

            public Window Window { get; }

            public void Hide(Hiding hiding) {
                switch (hiding) {
                    case Hiding.OtherTab:
                        Tabs.SelectedIndex = 1;
                        break;

                    case Hiding.Collapsed:
                        Tabs.Visibility = Visibility.Collapsed;
                        break;

                    case Hiding.Moved:
                        tab.Content = null;
                        break;

                    case Hiding.HiddenWindow:
                        Window.Hide();
                        break;
                }

                Window.UpdateLayout();
                Plot.IsVisible.Should().BeFalse();
            }

            public void Show(Hiding hiding) {
                switch (hiding) {
                    case Hiding.OtherTab:
                        Tabs.SelectedIndex = 0;
                        break;

                    case Hiding.Collapsed:
                        Tabs.Visibility = Visibility.Visible;
                        break;

                    case Hiding.Moved:
                        // The same size at another place, which only changes how lines are aligned with the pixels.
                        Plot.Width = Plot.ActualWidth;
                        Plot.Height = Plot.ActualHeight;
                        tab.Content = new Canvas { Margin = new Thickness(7.3, 5.6, 0, 0), Children = { Plot } };
                        break;

                    case Hiding.HiddenWindow:
                        Window.Show();
                        break;
                }

                Window.UpdateLayout();
                Plot.IsVisible.Should().BeTrue();
            }

            public void HideSeries(int index) {
                // Only the stock plot lists hidden series in the legend.
                Plot.Series[index].RenderInLegend = false;
                Plot.Series[index].Visibility = Visibility.Collapsed;
            }

            public void ChangeDataInPlace() {
                silentPoints[1] = new DataPoint(5, 7);
                Plot.InvalidateFlag++;
            }

            public ScreenPoint PositionOf(DataPoint point) {
                return new ScreenPoint(Plot.ActualModel.Axes[0].Transform(point.X), Plot.ActualModel.Axes[1].Transform(point.Y));
            }

            public void Wheel(ScreenPoint position, int delta) {
                Plot.ActualController.HandleMouseWheel(Plot, new OxyMouseWheelEventArgs { Position = position, Delta = delta });
            }

            public void Press(OxyMouseButton button, ScreenPoint position) {
                Plot.ActualController.HandleMouseDown(Plot, new OxyMouseDownEventArgs { ChangedButton = button, ClickCount = 1, Position = position });
            }

            public void Drag(OxyMouseButton button, ScreenPoint from, ScreenPoint to) {
                Press(button, from);
                Plot.ActualController.HandleMouseMove(Plot, new OxyMouseEventArgs { Position = to });
                Plot.ActualController.HandleMouseUp(Plot, new OxyMouseEventArgs { Position = to });
            }

            public byte[] Picture() {
                Plot.UpdateLayout();
                var bitmap = new RenderTargetBitmap((int)Plot.ActualWidth, (int)Plot.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(Plot);

                var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
                bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
                pixels.Distinct().Count().Should().BeGreaterThan(2, "the plot must have been drawn");
                return pixels;
            }

            public void Dispose() {
                Window.Close();
            }
        }
    }
}
