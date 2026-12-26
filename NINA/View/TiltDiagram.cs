// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
using NINA.Image.ImageAnalysis;
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace NINA.View {

    public class TiltDiagram : FrameworkElement {
        public static readonly DependencyProperty MeasurementProperty = DependencyProperty.Register(
            nameof(Measurement), typeof(TiltMeasurement), typeof(TiltDiagram), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty RotationProperty = DependencyProperty.Register(
            nameof(Rotation), typeof(int), typeof(TiltDiagram), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FlipProperty = DependencyProperty.Register(
            nameof(Flip), typeof(int), typeof(TiltDiagram), new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty OverlayBrushProperty = DependencyProperty.Register(
            nameof(OverlayBrush), typeof(Brush), typeof(TiltDiagram), new FrameworkPropertyMetadata(Brushes.Gold, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush OverlayBrush { get => (Brush)GetValue(OverlayBrushProperty); set => SetValue(OverlayBrushProperty, value); }

        public TiltMeasurement Measurement { get => (TiltMeasurement)GetValue(MeasurementProperty); set => SetValue(MeasurementProperty, value); }
        public int Rotation { get => (int)GetValue(RotationProperty); set => SetValue(RotationProperty, value); }
        public int Flip { get => (int)GetValue(FlipProperty); set => SetValue(FlipProperty, value); }

        private static readonly int[] perimeter = { 0, 1, 2, 5, 8, 7, 6, 3 };
        private static readonly Typeface typeface = new Typeface("Segoe UI");

        protected override void OnRender(DrawingContext dc) {
            var result = Measurement;
            var size = Math.Min(ActualWidth, ActualHeight);
            if (result == null || result.Stars == 0 || size <= 0) { return; }
            var hfd = result.Regions;
            var max = perimeter.Max(i => hfd[i]) ?? 1;
            var center = new Point(ActualWidth / 2, ActualHeight / 2);
            var anchors = new Point[9];
            for (int i = 0; i < anchors.Length; i++) {
                double offset = 0.36 * size * (hfd[i] ?? max) / max;
                anchors[i] = new Point(center.X + (i % 3 - 1) * offset, center.Y + (i / 3 - 1) * offset);
            }
            var outline = new Pen(Brushes.Black, size * 0.005);
            var foreground = new Pen(OverlayBrush, size * 0.0025);
            void Segment(int a, int b, Pen pen) {
                if (hfd[a].HasValue && hfd[b].HasValue) { dc.DrawLine(pen, anchors[a], anchors[b]); }
            }
            foreach (var pen in new[] { outline, foreground }) {
                for (int i = 0; i < perimeter.Length; i++) {
                    Segment(perimeter[i], perimeter[(i + 1) % perimeter.Length], pen);
                }
                Segment(0, 8, pen);
                Segment(2, 6, pen);
            }

            // The image canvas rotates and mirrors its children. Apply the inverse
            // to each caption at its anchor so all values remain upright and legible.
            var upright = Matrix.Identity;
            upright.Scale(Flip, 1);
            upright.Rotate(-Rotation);
            var transform = new MatrixTransform(upright);
            double fontSize = 0.033 * size;
            for (int i = 0; i < anchors.Length; i++) {
                var label = new FormattedText(hfd[i]?.ToString("F2") ?? "—", CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, typeface, fontSize, OverlayBrush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.PushTransform(new TranslateTransform(anchors[i].X, anchors[i].Y));
                dc.PushTransform(transform);
                var pos = new Point(-label.Width / 2, -label.Height / 2);
                dc.DrawRoundedRectangle(Brushes.Black, null, new Rect(pos.X - fontSize * 0.12, pos.Y,
                    label.Width + fontSize * 0.24, label.Height), fontSize * 0.1, fontSize * 0.1);
                dc.DrawText(label, pos);
                dc.Pop();
                dc.Pop();
            }
        }
    }
}
