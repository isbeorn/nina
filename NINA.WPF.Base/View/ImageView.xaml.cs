#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Utility.Extensions;
using NINA.Image.ImageAnalysis;
using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NINA.WPF.Base.View {

    /// <summary>
    /// Interaction logic for ImageView.xaml
    /// </summary>
    public partial class ImageView : UserControl {
        private Point? lastCenterPositionOnTarget;
        private Point? lastMousePositionOnTarget;
        private Point? lastDragPoint;

        private double fittingScale = 1;

        // Images are numbered, so that a copy that took a while never replaces something newer.
        private int imageNumber;
        private int shownImageNumber;
        private bool isCreatingDisplayCopy;

        public object PART_ScrollViewerBinding => PART_ScrollViewer;

        public ImageView() {
            InitializeComponent();

            PART_ScrollViewer.SizeChanged += Sv_SizeChanged;
            PART_ScrollViewer.ScrollChanged += OnsvScrollChanged;
            PART_ScrollViewer.PreviewMouseWheel += OnPreviewMouseWheel;

            PART_ScrollViewer.MouseLeftButtonUp += OnMouseLeftButtonUp;
            PART_ScrollViewer.PreviewMouseLeftButtonDown += OnMouseLeftButtonDown;
            PART_ScrollViewer.PreviewMouseLeftButtonUp += OnMouseLeftButtonUp;
            PART_ScrollViewer.MouseMove += OnMouseMove;

            PART_ScaleTransform.ScaleX = fittingScale;
            PART_ScaleTransform.ScaleY = fittingScale;
            PART_TextblockScale.Text = 1d.ToString("P0", CultureInfo.InvariantCulture);

            IsVisibleChanged += OnIsVisibleChanged;
        }

        public static readonly DependencyProperty RightMouseButtonDownCommandProperty =
            DependencyProperty.Register(nameof(RightMouseButtonDownCommand), typeof(ICommand), typeof(ImageView), new PropertyMetadata(null));

        public ICommand RightMouseButtonDownCommand {
            get => (ICommand)GetValue(RightMouseButtonDownCommandProperty);
            set => SetValue(RightMouseButtonDownCommandProperty, value);
        }

        public static readonly DependencyProperty RightMouseButtonUpCommandProperty =
            DependencyProperty.Register(nameof(RightMouseButtonUpCommand), typeof(ICommand), typeof(ImageView), new PropertyMetadata(null));

        public ICommand RightMouseButtonUpCommand {
            get => (ICommand)GetValue(RightMouseButtonUpCommandProperty);
            set => SetValue(RightMouseButtonUpCommandProperty, value);
        }

        public static readonly DependencyProperty RightMouseButtonMoveCommandProperty =
            DependencyProperty.Register(nameof(RightMouseButtonMoveCommand), typeof(ICommand), typeof(ImageView), new PropertyMetadata(null));

        public ICommand RightMouseButtonMoveCommand {
            get => (ICommand)GetValue(RightMouseButtonMoveCommandProperty);
            set => SetValue(RightMouseButtonMoveCommandProperty, value);
        }

        public static readonly DependencyProperty ZoomInCommandProperty =
            DependencyProperty.Register(nameof(ZoomInCommand), typeof(ICommand), typeof(ImageView), new PropertyMetadata(null));

        public ICommand ZoomInCommand {
            get => (ICommand)GetValue(ZoomInCommandProperty);
            set => SetValue(ZoomInCommandProperty, value);
        }

        public static readonly DependencyProperty ZoomOutCommandProperty =
            DependencyProperty.Register(nameof(ZoomOutCommand), typeof(ICommand), typeof(ImageView), new PropertyMetadata(null));

        public ICommand ZoomOutCommand {
            get => (ICommand)GetValue(ZoomOutCommandProperty);
            set => SetValue(ZoomOutCommandProperty, value);
        }

        public static readonly DependencyProperty ScrollEnabledProperty =
            DependencyProperty.Register(nameof(ScrollEnabled), typeof(bool), typeof(ImageView), new PropertyMetadata(true));

        public bool ScrollEnabled {
            get => (bool)GetValue(ScrollEnabledProperty);
            set => SetValue(ScrollEnabledProperty, value);
        }

        public static readonly DependencyProperty ImageAreaContentProperty =
            DependencyProperty.Register(nameof(ImageAreaContent), typeof(object), typeof(ImageView));

        public object ImageAreaContent {
            get => (object)GetValue(ImageAreaContentProperty);
            set => SetValue(ImageAreaContentProperty, value);
        }

        public static readonly DependencyProperty ButtonHeaderContentProperty =
            DependencyProperty.Register(nameof(ButtonHeaderContent), typeof(object), typeof(ImageView));

        public object ButtonHeaderContent {
            get => (object)GetValue(ButtonHeaderContentProperty);
            set => SetValue(ButtonHeaderContentProperty, value);
        }

        public static readonly DependencyProperty ImageProperty =
            DependencyProperty.Register(nameof(Image), typeof(BitmapSource), typeof(ImageView), new PropertyMetadata(null, OnImageChanged));

        public BitmapSource Image {
            get => (BitmapSource)GetValue(ImageProperty);
            set => SetValue(ImageProperty, value);
        }

        public double ImageRotation {
            get => (double)GetValue(ImageRotationProperty);
            set => SetValue(ImageRotationProperty, value);
        }

        public static readonly DependencyProperty ImageRotationProperty =
            DependencyProperty.Register(nameof(ImageRotation), typeof(double), typeof(ImageView), new PropertyMetadata(0d));
        public double ImageFlip {
            get => (double)GetValue(ImageFlipProperty);
            set => SetValue(ImageFlipProperty, value);
        }

        public static readonly DependencyProperty ImageFlipProperty =
            DependencyProperty.Register(nameof(ImageFlip), typeof(double), typeof(ImageView), new PropertyMetadata(1d));

        public double RectangleOpacity {
            get => (double)GetValue(RectangleOpacityProperty);
            set => SetValue(RectangleOpacityProperty, value);
        }

        public static readonly DependencyProperty RectangleOpacityProperty =
            DependencyProperty.Register(nameof(RectangleOpacity), typeof(double), typeof(ImageView));

        public int RectangleFontSize {
            get => (int)GetValue(RectangleFontSizeProperty);
            set => SetValue(RectangleFontSizeProperty, value);
        }

        public static readonly DependencyProperty RectangleFontSizeProperty =
            DependencyProperty.Register(nameof(RectangleFontSize), typeof(int), typeof(ImageView));

        private static void OnImageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
            var view = (ImageView)d;
            view.imageNumber++;
            view.ShowNewestImage();
        }

        private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) {
            DisplayBitmap.OnViewVisibilityChanged((bool)e.NewValue);

            if (IsVisible && imageNumber > shownImageNumber) {
                ShowNewestImage();
            }
        }

        private void ShowNewestImage() {
            if (!DisplayBitmap.NeedsCopy(Image)) {
                ShowImage(Image, Image, imageNumber);
            } else if (!IsVisible) {
                // The number stays, so that the image is still shown when the view becomes visible.
                ShowImage(Image, CreatePlaceholder(Image), shownImageNumber);
            } else if (!isCreatingDisplayCopy) {
                isCreatingDisplayCopy = true;
                var image = Image;
                var number = imageNumber;
                Task.Run(() => CreateDisplayCopy(image, number));
            }
        }

        /// <summary>
        /// WPF also converts images in hidden views, on the UI thread. The empty placeholder prevents that. It has the size of the
        /// image, so that the view keeps its zoom and scroll position.
        /// </summary>
        private static DrawingImage CreatePlaceholder(BitmapSource image) {
            var area = new RectangleGeometry(new Rect(0, 0, image.Width, image.Height));
            var placeholder = new DrawingImage(new GeometryDrawing(Brushes.Transparent, null, area));
            placeholder.Freeze();
            return placeholder;
        }

        private void CreateDisplayCopy(BitmapSource image, int number) {
            var copy = DisplayBitmap.Get(image);
            Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() => OnDisplayCopyCreated(image, copy, number)));
        }

        private void OnDisplayCopyCreated(BitmapSource image, BitmapSource copy, int number) {
            isCreatingDisplayCopy = false;

            if (number > shownImageNumber) {
                ShowImage(image, copy, number);
            }

            if (imageNumber > shownImageNumber) {
                ShowNewestImage();
            }
        }

        private void ShowImage(BitmapSource image, ImageSource displayedImage, int number) {
            PART_Image.Source = displayedImage;
            shownImageNumber = number;

            // Runs after the rendering pass, which still uses the image before.
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => ReportShown(image)));
        }

        private void ReportShown(BitmapSource image) {
            // A view on a hidden tab has the image at once, but the visible one still draws the image before.
            if (IsVisible || !DisplayBitmap.IsAnyViewVisible) {
                DisplayBitmap.SetShown(image);
            }
        }

        private void Sv_SizeChanged(object sender, SizeChangedEventArgs e) {
            RecalculateScalingFactors();
        }

        private void OnMouseMove(object sender, MouseEventArgs e) {
            if (lastDragPoint.HasValue) {
                Point posNow = e.GetPosition(PART_ScrollViewer);

                double dX = posNow.X - lastDragPoint.Value.X;
                double dY = posNow.Y - lastDragPoint.Value.Y;

                lastDragPoint = posNow;

                PART_ScrollViewer.ScrollToHorizontalOffset(PART_ScrollViewer.HorizontalOffset - dX);
                PART_ScrollViewer.ScrollToVerticalOffset(PART_ScrollViewer.VerticalOffset - dY);
            }
        }

        private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e) {
            var mousePos = e.GetPosition(PART_ScrollViewer);
            if (!PART_ImageViewContent.IsHitTestVisible || !PART_ImageViewContent.IsMouseOver) {
                if (mousePos.X <= PART_ScrollViewer.ViewportWidth && mousePos.Y <
                PART_ScrollViewer.ViewportHeight) {
                    PART_ScrollViewer.Cursor = Cursors.SizeAll;
                    lastDragPoint = mousePos;
                    Mouse.Capture(PART_ScrollViewer);
                }
            }
        }

        private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e) {
            if (ScrollEnabled) {
                lastMousePositionOnTarget = Mouse.GetPosition(PART_Canvas);

                var val = PART_ScaleTransform.ScaleX;
                if (e.Delta > 0) {
                    val += val * .25;
                }
                if (e.Delta < 0) {
                    val -= val * .25;
                }

                Zoom(val);

                var centerOfViewport = new Point(PART_ScrollViewer.ViewportWidth / 2,
                                                 PART_ScrollViewer.ViewportHeight / 2);
                lastCenterPositionOnTarget = PART_ScrollViewer.TranslatePoint(centerOfViewport, PART_Canvas);
            }
        }

        private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e) {
            PART_ScrollViewer.Cursor = Cursors.Arrow;
            PART_ScrollViewer.ReleaseMouseCapture();
            lastDragPoint = null;
        }

        private void Zoom(double val) {
            if (val <= 1) {
                PART_Image.SetValue(System.Windows.Media.RenderOptions.BitmapScalingModeProperty, System.Windows.Media.BitmapScalingMode.HighQuality);
            } else {
                PART_Image.SetValue(System.Windows.Media.RenderOptions.BitmapScalingModeProperty, System.Windows.Media.BitmapScalingMode.NearestNeighbor);
            }

            RecalculateScalingFactors();
            if (val < fittingScale) {
                val = fittingScale;
            } else if (val < 0) {
                val = 0;
            }

            PART_ScaleTransform.ScaleX = Math.Floor(val * 100) / 100d;
            PART_ScaleTransform.ScaleY = Math.Floor(val * 100) / 100d;

            PART_TextblockScale.Text = val.ToString("P0", CultureInfo.InvariantCulture);
        }

        private void OnSliderValueChanged(object sender,
             RoutedPropertyChangedEventArgs<double> e) {
            PART_ScaleTransform.ScaleX = e.NewValue;
            PART_ScaleTransform.ScaleY = e.NewValue;

            var centerOfViewport = new Point(PART_ScrollViewer.ViewportWidth / 2,
                                             PART_ScrollViewer.ViewportHeight / 2);
            lastCenterPositionOnTarget = PART_ScrollViewer.TranslatePoint(centerOfViewport, PART_Canvas);
        }

        private void RecalculateScalingFactors() {
            if (PART_Image?.ActualWidth > 0) {
                var scale = Math.Min(PART_ScrollViewer.ActualWidth / PART_Image.ActualWidth, PART_ScrollViewer.ActualHeight / PART_Image.ActualHeight);
                if (fittingScale != scale) {
                    var newScaleFactor = fittingScale / scale;
                    fittingScale = scale;
                }
                /*if (mode == 0) {
                    Zoom(1);
                } else if (mode == 1) {
                    Zoom(fittingScale);
                }*/
            }
        }

        private void OnsvScrollChanged(object sender, ScrollChangedEventArgs e) {
            if (e.ExtentHeightChange != 0 || e.ExtentWidthChange != 0) {
                Point? targetBefore = null;
                Point? targetNow = null;

                if (!lastMousePositionOnTarget.HasValue) {
                    if (lastCenterPositionOnTarget.HasValue) {
                        var centerOfViewport = new Point(PART_ScrollViewer.ViewportWidth / 2,
                                                         PART_ScrollViewer.ViewportHeight / 2);
                        Point centerOfTargetNow =
                              PART_ScrollViewer.TranslatePoint(centerOfViewport, PART_Canvas);

                        targetBefore = lastCenterPositionOnTarget;
                        targetNow = centerOfTargetNow;
                    }
                } else {
                    targetBefore = lastMousePositionOnTarget;
                    targetNow = Mouse.GetPosition(PART_Canvas);

                    lastMousePositionOnTarget = null;
                }

                if (targetBefore.HasValue) {
                    double deltaX = targetNow.Value.X - targetBefore.Value.X;
                    double deltaY = targetNow.Value.Y - targetBefore.Value.Y;

                    var rotRad = Astrometry.AstroUtil.ToRadians(ImageRotation);
                    var cos = Math.Cos(rotRad);
                    var sin = Math.Sin(rotRad);

                    var dXInTargetPixels = deltaX * cos - sin * deltaY;
                    var dYInTargetPixels = cos * deltaY + sin * deltaX;


                    double multiplicatorX = e.ExtentWidth / PART_Canvas.ActualWidth;
                    double multiplicatorY = e.ExtentHeight / PART_Canvas.ActualHeight;

                    double newOffsetX = PART_ScrollViewer.HorizontalOffset -
                                        dXInTargetPixels * multiplicatorX;
                    double newOffsetY = PART_ScrollViewer.VerticalOffset -
                                        dYInTargetPixels * multiplicatorY;

                    if (double.IsNaN(newOffsetX) || double.IsNaN(newOffsetY)) {
                        return;
                    }

                    PART_ScrollViewer.ScrollToHorizontalOffset(newOffsetX);
                    PART_ScrollViewer.ScrollToVerticalOffset(newOffsetY);
                }
            }
        }

        private void ButtonZoomIn_Click(object sender, RoutedEventArgs e) {
            if (TryExecuteZoomCommand(ZoomInCommand)) {
                return;
            }

            Zoom(PART_ScaleTransform.ScaleX + PART_ScaleTransform.ScaleX * 0.25);
            var centerOfViewport = new Point(PART_ScrollViewer.ViewportWidth / 2,
                                                         PART_ScrollViewer.ViewportHeight / 2);
            lastCenterPositionOnTarget =
                  PART_ScrollViewer.TranslatePoint(centerOfViewport, PART_Canvas);
        }

        private void ButtonZoomOut_Click(object sender, RoutedEventArgs e) {
            if (TryExecuteZoomCommand(ZoomOutCommand)) {
                return;
            }

            Zoom(PART_ScaleTransform.ScaleX - PART_ScaleTransform.ScaleX * 0.25);
            var centerOfViewport = new Point(PART_ScrollViewer.ViewportWidth / 2,
                                                         PART_ScrollViewer.ViewportHeight / 2);
            lastCenterPositionOnTarget =
                  PART_ScrollViewer.TranslatePoint(centerOfViewport, PART_Canvas);
        }

        private static bool TryExecuteZoomCommand(ICommand command) {
            if (command?.CanExecute(null) != true) {
                return false;
            }

            command.Execute(null);
            return true;
        }

        private void ButtonZoomReset_Click(object sender, RoutedEventArgs e) {
            RecalculateScalingFactors();
            Zoom(fittingScale * 0.9);
            Zoom(fittingScale);
        }

        private void ButtonZoomOneToOne_Click(object sender, RoutedEventArgs e) {
            Zoom(1);
        }

        private void PART_Canvas_SizeChanged(object sender, SizeChangedEventArgs e) {
            if (sender is Canvas i && e.PreviousSize.Width == 0 && e.PreviousSize.Height == 0 && e.NewSize.Width > 0 && e.NewSize.Height > 0) {
                var view = i.FindParent<ImageView>();
                if(view != null) { 
                    view.RecalculateScalingFactors();
                    view.Zoom(view.fittingScale * 0.9);
                    view.Zoom(view.fittingScale);
                }
            }
        }
    }
}
