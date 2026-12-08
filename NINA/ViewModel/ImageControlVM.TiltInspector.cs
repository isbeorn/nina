// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
using NINA.Astrometry;
using NINA.Core.Interfaces;
using NINA.Core.Locale;
using NINA.Core.Utility;
using NINA.Image.ImageAnalysis;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Windows.Media.Imaging;

namespace NINA.ViewModel {

    internal partial class ImageControlVM {
        private readonly IPluggableBehaviorSelector<IStarDetection> tiltDetector;
        private readonly SemaphoreSlim tiltWorker = new SemaphoreSlim(1);
        private CancellationTokenSource tiltRequest;

        public BitmapSource DisplayImage => ShowTiltInspector ? RenderedImage?.OriginalImage : Image;

        [ObservableProperty]
        public partial TiltMeasurement TiltResult { get; private set; }

        [ObservableProperty]
        public partial string TiltSummary { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DisplayImage))]
        public partial bool ShowTiltInspector { get; private set; }

        partial void OnShowTiltInspectorChanged(bool value) {
            if (value && ShowAberration) {
                ShowAberration = false;
                Image = RenderedImage?.Image;
            }

            RefreshTiltInspector();
        }

        private bool CanToggleTilt() => RenderedImage != null;

        [RelayCommand(CanExecute = nameof(CanToggleTilt))]
        private void ToggleTilt() {
            ShowTiltInspector = !ShowTiltInspector;
        }

        // Serialize state changes on the UI thread. A replacement exposure or a
        // toggle cancels the previous request, including requests queued for detection.
        private void RefreshTiltInspector() {
            var dispatcher = Application.Current.Dispatcher;
            if (!dispatcher.CheckAccess()) {
                dispatcher.InvokeAsync(RefreshTiltInspector);
                return;
            }
            tiltRequest?.Cancel();
            tiltRequest = null;
            TiltResult = null;
            TiltSummary = ShowTiltInspector ? Loc.Instance["LblTiltMeasuring"] : null;
            var frame = RenderedImage;
            if (ShowTiltInspector && frame != null) {
                tiltRequest = new CancellationTokenSource();
                _ = MeasureTiltAsync(frame, tiltRequest);
            }
        }

        private async Task MeasureTiltAsync(IRenderedImage frame, CancellationTokenSource request) {
            var token = request.Token;
            try {
                await tiltWorker.WaitAsync(token);
                TiltMeasurement measurement;
                string detectorName;
                try {
                    var settings = profileService.ActiveProfile.ImageSettings;
                    var detector = tiltDetector.GetBehavior();
                    var parameters = new StarDetectionParams { Sensitivity = settings.StarSensitivity, NoiseReduction = settings.NoiseReduction };
                    var debayeredHfr = settings.DebayeredHFR;
                    var stretchFactor = settings.AutoStretchFactor;
                    var clipping = settings.BlackClipping;
                    var rendered = frame as RenderedImage;
                    var cachedStars = rendered?.FullFieldStars;
                    detectorName = cachedStars != null ? rendered.StarDetectorName : detector.Name;
                    measurement = await Task.Run(async () => {
                        var stars = cachedStars;
                        if (stars == null) {
                            // Build a clean detection image from the raw exposure. The
                            // display may already contain the user's per-star annotations.
                            var source = frame.RawImageData.RenderImage();
                            if (frame is IDebayeredImage color) {
                                source = source.Debayer(saveLumChannel: debayeredHfr, bayerPattern: color.BayerPattern);
                            }
                            token.ThrowIfCancellationRequested();
                            source = await source.Stretch(stretchFactor, clipping, false);
                            token.ThrowIfCancellationRequested();
                            var detection = await detector.Detect(source, source.Image.Format, parameters, null, token);
                            stars = detection?.StarList;
                        }
                        token.ThrowIfCancellationRequested();
                        var size = frame.RawImageData.Properties;
                        return TiltMeasurement.Measure(stars ?? Array.Empty<DetectedStar>(), size.Width, size.Height);
                    }, token);
                } finally {
                    tiltWorker.Release();
                }
                if (!token.IsCancellationRequested && ReferenceEquals(frame, RenderedImage)) {
                    TiltResult = measurement;
                    TiltSummary = FormatTilt(measurement, frame, detectorName);
                }
            } catch (OperationCanceledException) when (token.IsCancellationRequested) {
            } catch (Exception ex) {
                Logger.Error(ex);
                if (!token.IsCancellationRequested && ReferenceEquals(frame, RenderedImage)) {
                    TiltSummary = string.Format(Loc.Instance["LblTiltFailed"], ex.Message);
                }
            } finally {
                if (ReferenceEquals(request, tiltRequest)) { tiltRequest = null; }
                request.Dispose();
            }
        }

        internal static string FormatTilt(TiltMeasurement result, IRenderedImage frame, string detectorName) {
            string Number(double? value) => value?.ToString("F2", CultureInfo.CurrentCulture) ?? "—";
            string median = result.MedianHfd.HasValue ? Number(result.MedianHfd) + " px" : "—";
            var camera = frame.RawImageData.MetaData?.Camera;
            var telescope = frame.RawImageData.MetaData?.Telescope;
            if (result.MedianHfd.HasValue && camera?.BinX > 0 && camera.BinX == camera.BinY && telescope?.FocalLength > 0 && camera.PixelSize > 0) {
                var scale = AstroUtil.ArcsecPerPixel(camera.BinX * camera.PixelSize, telescope.FocalLength);
                if (double.IsFinite(scale)) { median += $" ({result.MedianHfd * scale:F1}″)"; }
            }
            string tilt = result.TiltPercent is double percent
                ? $"{Number(result.TiltHfd)} px ({percent:F0}%, {TiltGrade(percent)})" : "—";
            string offAxis = result.OffAxisHfd.HasValue ? Number(result.OffAxisHfd) + " px" : "—";
            var summary = string.Format(Loc.Instance["LblTiltSummary"], median, tilt, result.Stars, offAxis, detectorName);
            return result.Regions.All(value => value.HasValue) && result.OffAxisHfd.HasValue
                ? summary : summary + "   " + string.Format(Loc.Instance["LblTiltSparse"], TiltMeasurement.MinimumStars);
        }

        private static string TiltGrade(double percent) => Loc.Instance[percent switch {
            < 5 => "LblTiltGradeNone",
            < 10 => "LblTiltGradeAlmostNone",
            < 15 => "LblTiltGradeMild",
            < 20 => "LblTiltGradeModerate",
            < 30 => "LblTiltGradeSevere",
            _ => "LblTiltGradeExtreme"
        }];
    }
}
