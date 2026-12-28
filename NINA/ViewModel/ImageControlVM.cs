#region "copyright"
/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors 

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/
#endregion "copyright"
using NINA.Equipment.Equipment.MyCamera;
using NINA.Profile.Interfaces;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using NINA.PlateSolving;
using NINA.ViewModel.Interfaces;
using NINA.Core.Enum;
using NINA.Equipment.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Astrometry;
using NINA.WPF.Base.Behaviors;
using NINA.Core.Utility.Notification;
using NINA.Core.Locale;
using NINA.Image.ImageAnalysis;
using NINA.Core.Utility.WindowService;
using NINA.Image.Interfaces;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Equipment.Equipment;
using NINA.WPF.Base.ViewModel;
using Accord.IO;
using System.Runtime.InteropServices;
using System.Drawing.Imaging;

namespace NINA.ViewModel {

    internal class ImageControlVM : DockableVM, ICameraConsumer, IImageControlVM {

        public ImageControlVM(
            IProfileService profileService, 
            ICameraMediator cameraMediator, 
            ITelescopeMediator telescopeMediator, 
            IImagingMediator imagingMediator,
            IApplicationStatusMediator applicationStatusMediator) : base(profileService) {
            Title = Loc.Instance["LblImage"];
            ImageGeometry = (System.Windows.Media.GeometryGroup)System.Windows.Application.Current.Resources["PictureSVG"];

            this.cameraMediator = cameraMediator;
            this.cameraMediator.RegisterConsumer(this);

            this.telescopeMediator = telescopeMediator;
            this.imagingMediator = imagingMediator;
            this.applicationStatusMediator = applicationStatusMediator;
            AutoStretch = profileService.ActiveProfile.ImageSettings.AutoStretch;
            DetectStars = profileService.ActiveProfile.ImageSettings.DetectStars;
            ShowCrossHair = false;
            ShowBahtinovAnalyzer = false;

            _progress = new Progress<ApplicationStatus>(p => Status = p);

            PrepareImageCommand = new AsyncCommand<bool>(() => ProcessImageHelper());
            PlateSolveImageCommand = new AsyncCommand<bool>(() => PlateSolveImage(), (object o) => Image != null);
            CancelPlateSolveImageCommand = new RelayCommand(CancelPlateSolveImage);
            DragStartCommand = new RelayCommand(BahtinovDragStart);
            DragStopCommand = new RelayCommand(BahtinovDragStop);
            DragMoveCommand = new RelayCommand(BahtinovDragMove);
            InspectAberrationCommand = new AsyncCommand<bool>(() => InspectAberration(), (object o) => Image != null);
            RotateImageCommand = new RelayCommand((object o) => ImageRotation += 90);

            PixelPeepStartCommand = new RelayCommand(PixelPeeperStart);
            PixelPeepMoveCommand = new RelayCommand(PixelPeeperMove);
            PixelPeepEndCommand = new RelayCommand(PixelPeeperStop);

            BahtinovRectangle = new ObservableRectangle(0, 0, 200, 200);
            BahtinovRectangle.PropertyChanged += Rectangle_PropertyChanged;
        }

        private bool showPixelPeeper;

        public bool ShowPixelPeeper {
            get => showPixelPeeper;
            set {
                showPixelPeeper = value;
                RaisePropertyChanged();
            }
        }

        private BitmapSource pixelPeepImage;

        public BitmapSource PixelPeepImage {
            get => pixelPeepImage;
            private set {
                pixelPeepImage = value;
                RaisePropertyChanged();
            }
        }

        private PixelPeep pixelPeep;
        public PixelPeep PixelPeep {
            get => pixelPeep;
            set {
                pixelPeep = value;
                RaisePropertyChanged();
            }
        }

        private void PixelPeeperStart(object o) {
            ShowPixelPeeper = true && !ShowAberration;
            if(ShowPixelPeeper) { 
                PixelPeeperMove(o);
            }

        }

        private void PixelPeeperMove(object o) {
            if (o != null) {
                try {
                    var p = (Point)o;
                    var x = (int)p.X;
                    var y = (int)p.Y;

                    var width = RenderedImage.Image.PixelWidth;
                    var height = RenderedImage.Image.PixelHeight;

                    if(width == Image.PixelWidth && height == Image.PixelHeight) { 
                        var idx = x + y * width;
                        if (idx < 0) {
                            idx = 0;
                        } else if (idx > RenderedImage.RawImageData.Data.FlatArray.Length - 1) {
                            idx = RenderedImage.RawImageData.Data.FlatArray.Length - 1;
                        }

                        var rectX = Math.Max(x - 12, 0);
                        var rectY = Math.Max(y - 12, 0);
                        var rectWidth = 25;
                        var rectHeight = 25;

                        if ((rectX + 25) > width) {
                            rectX = width - rectWidth;
                        }
                        if ((rectY + 25) > height) {
                            rectY = height - rectHeight;
                        }

                        rectX = Math.Max(0, rectX);
                        rectY = Math.Max(0, rectY);
                        rectWidth = Math.Min(this.Image.PixelWidth, rectWidth);
                        rectHeight = Math.Min(this.Image.PixelHeight, rectHeight);

                        long sum = 0;
                        ushort max = 0;
                        ushort min = ushort.MaxValue;
                        long points = 0;
                        for(var i = rectX; i < rectX + rectWidth; i++) {
                            for (var j = rectY; j < rectY + rectHeight; j++) {
                                var pixelIdx = i + j * width;
                                var point = RenderedImage.RawImageData.Data.FlatArray[pixelIdx];
                                sum += point;
                                max = Math.Max(max, point);
                                min = Math.Min(min, point);
                                points++;
                            }
                        }
                        var mean = sum / (double)points;

                        PixelPeep = new PixelPeep(rectX, rectY, RenderedImage.RawImageData.Data.FlatArray[idx], min, max, mean);

                        var rect = new Int32Rect(rectX, rectY, rectWidth, rectHeight);
                        var crop = new CroppedBitmap(this.Image, rect);                
                        PixelPeepImage = new WriteableBitmap(crop);
                    }
                } catch(Exception) { }
            }
        }

        private void PixelPeeperStop(object o) {
            ShowPixelPeeper = false;

            PixelPeep = new PixelPeep(0, 0, 0, 0, 0, 0);
            PixelPeepImage = null;
        }

        private async Task<bool> InspectAberration() {
            try {
                if(ShowAberration) { 
                    await Task.Run(ShowNewestAberrationMosaic);
                } else {
                    await ProcessImageHelper();
                }
                return ShowAberration;
            } catch (OperationCanceledException) {
                // A newer request processes the image.
                return false;
            } catch (Exception ex) {
                Logger.Error(ex);
                Notification.ShowError(ex.Message);
                return false;
            }
        }

        private async Task ShowNewestAberrationMosaic() {
            await ss.WaitAsync();

            try {
                await ShowAberrationMosaic();
            } finally {
                ss.Release();
            }
        }

        private async Task ShowAberrationMosaic() {
            var vm = new AberrationInspectorVM(profileService);
            await vm.Initialize(RenderedImage.Image);
            Image = vm.MosaicImage;
        }

        private void Rectangle_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e) {
            if (BahtinovRectangle.Width > (Image?.Width * 0.8)) {
                BahtinovRectangle.Width = Image.Width * 0.8;
            }
            if (BahtinovRectangle.Height > (Image?.Height * 0.8)) {
                BahtinovRectangle.Height = Image.Height * 0.8;
            }
            BahtinovDragMove(new DragResult() { Delta = new Vector(0, 0), Mode = DragMode.Move });
        }

        private bool showAberration;

        public bool ShowAberration {
            get => showAberration;
            set {
                showAberration = value;
                if (value) { ShowBahtinovAnalyzer = false; }
                RaisePropertyChanged();
            }
        }

        private bool _showBahtinovAnalyzer;

        public bool ShowBahtinovAnalyzer {
            get => _showBahtinovAnalyzer;
            set {
                _showBahtinovAnalyzer = value;
                if (value) {
                    ShowCrossHair = false;
                    BahtinovDragMove(new DragResult() { Delta = new Vector(0, 0), Mode = DragMode.Move });
                }
                RaisePropertyChanged();
            }
        }

        private ObservableRectangle _rectangle;

        public ObservableRectangle BahtinovRectangle {
            get => _rectangle;
            set {
                _rectangle = value;
                RaisePropertyChanged();
            }
        }

        public double DragResizeBoundary { get; } = 10;

        private void BahtinovDragStart(object obj) {
        }

        private void BahtinovDragStop(object obj) {
        }

        private void BahtinovDragMove(object obj) {
            if (!ShowBahtinovAnalyzer || Image == null) {
                return;
            }

            BahtinovRectangle.PropertyChanged -= Rectangle_PropertyChanged;
            try {
                var dragResult = (DragResult)obj;

                if (dragResult.Mode == DragMode.Move) {
                    MoveRectangleInBounds(BahtinovRectangle, dragResult.Delta);
                } else {
                    ResizeRectangleBounds(BahtinovRectangle, dragResult.Delta, dragResult.Mode);
                }

                if (!IsLiveViewEnabled) {
                    AnalyzeBahtinov();
                }
            } finally {
                BahtinovRectangle.PropertyChanged += Rectangle_PropertyChanged;
            }
        }

        /// <summary>
        /// The analysis takes long for a large rectangle. While the rectangle is dragged only its newest position counts.
        /// </summary>
        private Task AnalyzeBahtinov() {
            var selection = Interlocked.Increment(ref bahtinovSelection);

            /* Get Pixels */
            var crop = new CroppedBitmap(Image, new Int32Rect((int)BahtinovRectangle.X, (int)BahtinovRectangle.Y, (int)BahtinovRectangle.Width, (int)BahtinovRectangle.Height));
            var pixels = BitmapCopy.Create(crop);
            var backgroundColor = profileService.ActiveProfile.ColorSchemaSettings.ColorSchema.BackgroundColor;

            return Task.Run(async () => {
                await bahtinovGate.WaitAsync();

                try {
                    if (!IsNewestBahtinovSelection(selection)) {
                        return;
                    }

                    var result = new BahtinovAnalysis(pixels, backgroundColor).GrabBahtinov();
                    if (IsNewestBahtinovSelection(selection)) {
                        BahtinovImage = result;
                    }
                } catch (Exception ex) {
                    Logger.Error(ex);
                } finally {
                    bahtinovGate.Release();
                }
            });
        }

        private bool IsNewestBahtinovSelection(int selection) {
            return ShowBahtinovAnalyzer && selection == Volatile.Read(ref bahtinovSelection);
        }

        private void ResizeRectangleBounds(ObservableRectangle rect, Vector vector, DragMode mode) {
            if (mode == DragMode.Resize_Top_Left) {
                rect.X += vector.X;
                rect.Y += vector.Y;
                rect.Width -= vector.X;
                rect.Height -= vector.Y;
            } else if (mode == DragMode.Resize_Top_Right) {
                rect.Y += vector.Y;
                rect.Width += vector.X;
                rect.Height -= vector.Y;
            } else if (mode == DragMode.Resize_Bottom_Left) {
                rect.X += vector.X;
                rect.Width -= vector.X;
                rect.Height += vector.Y;
            } else if (mode == DragMode.Resize_Left) {
                rect.X += vector.X;
                rect.Width -= vector.X;
            } else if (mode == DragMode.Resize_Right) {
                rect.Width += vector.X;
            } else if (mode == DragMode.Resize_Top) {
                rect.Y += vector.Y;
                rect.Height -= vector.Y;
            } else if (mode == DragMode.Resize_Bottom) {
                rect.Height += vector.Y;
            } else {
                rect.Width += vector.X;
                rect.Height += vector.Y;
            }

            CheckRectangleBounds(rect);
        }

        private void CheckRectangleBounds(ObservableRectangle rect) {
            rect.Width = Math.Round(rect.Width, 0);
            rect.Height = Math.Round(rect.Height, 0);
            /* Check boundaries */
            if (rect.X + rect.Width > Image.Width) {
                rect.X = Image.Width - rect.Width;
            }
            if (rect.Y + rect.Height > Image.Height) {
                rect.Y = Image.Height - rect.Height;
            }
            if (rect.X < 0) {
                rect.X = 0;
            }
            if (rect.Y < 0) {
                rect.Y = 0;
            }
            if (rect.Width > Image.Width) {
                rect.Width = Image.Width;
            }
            if (rect.Height > Image.Height) {
                rect.Height = Image.Height;
            }
            if (rect.Width < 20) {
                rect.Width = 20;
            }
            if (rect.Height < 20) {
                rect.Height = 20;
            }
        }

        private void MoveRectangleInBounds(ObservableRectangle rect, Vector vector) {
            rect.X += vector.X;
            rect.Y += vector.Y;
            CheckRectangleBounds(rect);
        }

        private BahtinovImage _bahtinovImage;

        public BahtinovImage BahtinovImage {
            get => _bahtinovImage;
            private set {
                _bahtinovImage = value;
                RaisePropertyChanged();
            }
        }

        public ICommand RotateImageCommand { get; private set; }
        public IAsyncCommand InspectAberrationCommand { get; private set; }
        public ICommand DragStartCommand { get; private set; }
        public ICommand DragStopCommand { get; private set; }
        public ICommand DragMoveCommand { get; private set; }
        public ICommand PixelPeepStartCommand { get; private set; }
        public ICommand PixelPeepEndCommand { get; private set; }
        public ICommand PixelPeepMoveCommand { get; private set; }

        private IWindowServiceFactory windowServiceFactory;

        public IWindowServiceFactory WindowServiceFactory {
            get {
                if (windowServiceFactory == null) {
                    windowServiceFactory = new WindowServiceFactory();
                }
                return windowServiceFactory;
            }
            set => windowServiceFactory = value;
        }

        private IWindowService service;
        private PlateSolvingStatusVM plateSolveStatusVM;
        private async Task<bool> PlateSolveImage() {
            if (this.RenderedImage != null) {
                try {
                    if(plateSolveStatusVM == null) {
                        plateSolveStatusVM = new PlateSolvingStatusVM();
                        service = WindowServiceFactory.Create();
                    } else {
                        await service.Close();
                    }

                    _plateSolveToken?.Dispose();
                    _plateSolveToken = new CancellationTokenSource();

                    var plateSolver = PlateSolverFactory.GetPlateSolver(profileService.ActiveProfile.PlateSolveSettings);
                    var blindSolver = PlateSolverFactory.GetBlindSolver(profileService.ActiveProfile.PlateSolveSettings);
                    var parameter = new PlateSolveParameter() {
                        Binning = cameraInfo?.BinX ?? 1,
                        Coordinates = telescopeMediator.GetCurrentPosition(),
                        DownSampleFactor = profileService.ActiveProfile.PlateSolveSettings.DownSampleFactor,
                        FocalLength = profileService.ActiveProfile.TelescopeSettings.FocalLength,
                        MaxObjects = profileService.ActiveProfile.PlateSolveSettings.MaxObjects,
                        PixelSize = profileService.ActiveProfile.CameraSettings.PixelSize,
                        Regions = profileService.ActiveProfile.PlateSolveSettings.Regions,
                        SearchRadius = profileService.ActiveProfile.PlateSolveSettings.SearchRadius,
                        BlindFailoverEnabled = profileService.ActiveProfile.PlateSolveSettings.BlindFailoverEnabled
                    };

                    var imageSolver = new ImageSolver(plateSolver, blindSolver);

                    
                    service.Show(plateSolveStatusVM, this.Title + " - " + plateSolveStatusVM.Title, ResizeMode.CanResize, WindowStyle.ToolWindow);
                    plateSolveStatusVM.PlateSolveResult = null;
                    plateSolveStatusVM.Thumbnail = await this.RenderedImage.GetThumbnail();
                    var result = await imageSolver.Solve(this.RenderedImage.RawImageData, parameter, plateSolveStatusVM.CreateLinkedProgress(_progress), _plateSolveToken.Token);
                    if(result.Success && telescopeMediator.GetInfo().Connected) { 
                        var scopePosition = telescopeMediator.GetCurrentPosition();
                        var resultCoordinates = result.Coordinates.Transform(scopePosition.Epoch);

                        result.Separation = scopePosition - resultCoordinates;
                    }
                    plateSolveStatusVM.PlateSolveResult = result;
                } catch (OperationCanceledException) {
                } catch (Exception ex) {
                    Logger.Error(ex);
                    Notification.ShowError(ex.Message);
                    _progress.Report(new ApplicationStatus() { Status = string.Empty });
                }
                return true;
            } else {
                return false;
            }
        }

        private IProgress<ApplicationStatus> _progress;

        private void CancelPlateSolveImage(object o) {
            try { _plateSolveToken?.Cancel(); } catch { }
        }

        private CancellationTokenSource _plateSolveToken;

        private IRenderedImage _renderedImage;

        public IRenderedImage RenderedImage {
            get => _renderedImage;
            set {
                _renderedImage = value;
                RaisePropertyChanged();
            }
        }

        private int imageRotation;
        public int ImageRotation {
            get => imageRotation;
            set {
                imageRotation = (int)AstroUtil.EuclidianModulus(value, 360);
                RaisePropertyChanged();
            }
        }

        private bool imageFlip = false;
        public bool ImageFlip {
            get => imageFlip;
            set {
                imageFlip = value;
                if (imageFlip) {
                    ImageFlipValue = -1;
                } else {
                    ImageFlipValue = 1;
                }
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(ImageFlipValue));
            }
        }

        public int ImageFlipValue { get; private set; } = 1;

        private BitmapSource _image;

        public BitmapSource Image {
            get => _image;
            set {
                _image = value;
                if (_image != null) {
                    if (ShowBahtinovAnalyzer) {
                        ResizeRectangleToImageSize(_image, BahtinovRectangle);
                    }
                }
                RaisePropertyChanged();
            }
        }

        private void ResizeRectangleToImageSize(BitmapSource image, ObservableRectangle rectangle) {
            if (rectangle.X < 0 || rectangle.Y < 0
                || rectangle.X + rectangle.Width > image.PixelWidth
                || rectangle.Y + rectangle.Height > image.PixelHeight) {
                rectangle.X = image.PixelWidth / 2 - rectangle.Width / 2;
                rectangle.Y = image.PixelHeight / 2 - rectangle.Height / 2;
            }
        }

        private bool _autoStretch;

        public bool AutoStretch {
            get => _autoStretch;
            set {
                _autoStretch = value;
                profileService.ActiveProfile.ImageSettings.AutoStretch = value;
                if (!_autoStretch && _detectStars) { _detectStars = false; RaisePropertyChanged(nameof(DetectStars)); }
                RaisePropertyChanged();
            }
        }

        private async Task<bool> ProcessImageHelper() {
            try { _prepImageCancellationSource?.Cancel(); } catch { }
            _prepImageCancellationSource?.Dispose();
            _prepImageCancellationSource = new CancellationTokenSource();
            var token = _prepImageCancellationSource.Token;

            // Image processing can run synchronously even when it returns a Task.
            await Task.Run(() => ReprocessImage(token), token);
            return true;
        }

        private async Task ReprocessImage(CancellationToken token) {
            await ss.WaitAsync(token);

            try {
                // Read after the wait, a frame that was still being prepared is the one to process now.
                var renderedImage = RenderedImage;
                if (renderedImage != null) {
                    await ProcessAndUpdateImage(renderedImage.ReRender(), new PrepareImageParameters(), token);
                }
            } finally {
                ss.Release();
            }
        }

        public AsyncCommand<bool> PrepareImageCommand { get; private set; }

        private CancellationTokenSource _prepImageCancellationSource;

        private bool _showCrossHair;

        public bool ShowCrossHair {
            get => _showCrossHair;
            set {
                _showCrossHair = value;
                if (value) {
                    ShowBahtinovAnalyzer = false;
                }
                RaisePropertyChanged();
            }
        }

        private bool _detectStars;

        public bool DetectStars {
            get => _detectStars;
            set {
                _detectStars = value;
                profileService.ActiveProfile.ImageSettings.DetectStars = value;
                if (_detectStars) { _autoStretch = true; RaisePropertyChanged(nameof(AutoStretch)); }
                RaisePropertyChanged();
            }
        }

        private ApplicationStatus _status;

        public ApplicationStatus Status {
            get => _status;
            set {
                _status = value;
                _status.Source = Title;
                RaisePropertyChanged();

                applicationStatusMediator.StatusUpdate(_status);
            }
        }

        public IAsyncCommand PlateSolveImageCommand { get; private set; }

        public ICommand CancelPlateSolveImageCommand { get; private set; }

        public bool IsLiveViewEnabled { get; internal set; }

        public static SemaphoreSlim ss = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim bahtinovGate = new SemaphoreSlim(1, 1);
        private int bahtinovSelection;
        private readonly ReplacedFrameCollector frameCollector = new ReplacedFrameCollector();
        private int waitingFrames;
        private ICameraMediator cameraMediator;
        private IImagingMediator imagingMediator;
        private CameraInfo cameraInfo = DeviceInfo.CreateDefaultInstance<CameraInfo>();
        private ITelescopeMediator telescopeMediator;
        private IApplicationStatusMediator applicationStatusMediator;

        public event EventHandler<ImagePreparedEventArgs> ImagePrepared;

        public async Task<IRenderedImage> PrepareImage(
            IImageData data,
            PrepareImageParameters parameters,
            CancellationToken cancelToken) {
            Interlocked.Increment(ref waitingFrames);
            try {
                await ss.WaitAsync(cancelToken);
            } finally {
                Interlocked.Decrement(ref waitingFrames);
            }

            try {
                if (data == null) {
                    return null;
                }

                _progress.Report(new ApplicationStatus() { Status = Loc.Instance["LblPrepareImage"] });

                var renderedImage = data.RenderImage();
                if (data.Properties.IsBayered && profileService.ActiveProfile.ImageSettings.DebayerImage) {
                    _progress.Report(new ApplicationStatus() { Status = Loc.Instance["LblDebayeringImage"] });
                    var unlinkedStretch = profileService.ActiveProfile.ImageSettings.UnlinkedStretch;
                    var detectStars = parameters.DetectStars.HasValue ? parameters.DetectStars.Value : DetectStars;
                    var starDetection = profileService.ActiveProfile.ImageSettings.DebayeredHFR && detectStars;

                    var bayerPattern = cameraInfo.SensorType;
                    int bayerOffsetX = cameraInfo.BayerOffsetX;
                    int bayerOffsetY = cameraInfo.BayerOffsetY;
                    if (profileService.ActiveProfile.CameraSettings.BayerPattern != BayerPatternEnum.Auto) {
                        bayerPattern = (SensorType)profileService.ActiveProfile.CameraSettings.BayerPattern;
                        bayerOffsetX = 0;
                        bayerOffsetY = 0;
                    } else {
                        // Raw decoders can report the Bayer phase at the visible image origin.
                        // Prefer that concrete pattern over Auto defaults, but ignore placeholder sensor categories.
                        var imageCamera = data.MetaData?.Camera;
                        var imageSensorType = imageCamera?.SensorType;
                        if (imageSensorType.HasValue && imageSensorType.Value != SensorType.Monochrome && imageSensorType.Value != SensorType.Color) {
                            bayerPattern = imageSensorType.Value;
                            bayerOffsetX = imageCamera.BayerOffsetX;
                            bayerOffsetY = imageCamera.BayerOffsetY;
                        }
                    }

                    bayerPattern = BayerPatternUtility.ApplyOffsets(bayerPattern, bayerOffsetX, bayerOffsetY);
                    renderedImage = renderedImage.Debayer(saveColorChannels: unlinkedStretch, saveLumChannel: starDetection, bayerPattern: bayerPattern);
                }

                return await ProcessAndUpdateImage(renderedImage, parameters, cancelToken);
            } finally {
                _progress.Report(new ApplicationStatus() { Status = string.Empty });
                ss.Release();
            }
        }

        private async Task<IRenderedImage> ProcessAndUpdateImage(
            IRenderedImage renderedImage,
            PrepareImageParameters parameters,
            CancellationToken cancelToken) {
            var processedImage = await ProcessImage(renderedImage, parameters, cancelToken);
            ImagePrepared?.Invoke(this, new ImagePreparedEventArgs { RenderedImage = renderedImage, Parameters = parameters });            

            this.RenderedImage = processedImage;
            if (ShowAberration) {
                try {
                    if (new AberrationInspectorVM(profileService).IsLargeEnough(processedImage.Image)) {
                        await ShowAberrationMosaic();
                    } else {
                        this.Image = processedImage.Image;
                    }
                } catch (Exception ex) {
                    Logger.Error(ex);
                    Notification.ShowError(ex.Message);
                }
            } else {
                this.Image = processedImage.Image;
            }            

            (renderedImage as IDebayeredImage)?.DebayeredData?.ReleaseLum();
            frameCollector.OnFrameReplaced(processedImage.Image, DisplayBitmap.WhenShown(this.Image), Volatile.Read(ref waitingFrames) > 0);

            if (ShowBahtinovAnalyzer) {
                await AnalyzeBahtinov();
            }
            return processedImage;
        }

        private async Task<IRenderedImage> ProcessImage(
            IRenderedImage renderedImage,
            PrepareImageParameters parameters,
            CancellationToken cancelToken) {
            var detectStars = parameters.DetectStars.HasValue ? parameters.DetectStars.Value : DetectStars;
            var autoStretch = detectStars || (parameters.AutoStretch.HasValue ? parameters.AutoStretch.Value : AutoStretch);
            var processedImage = renderedImage;
            if (autoStretch) {
                _progress.Report(new ApplicationStatus() { Status = Loc.Instance["LblStretchImage"] });
                var unlinkedStretch = renderedImage.RawImageData.Properties.IsBayered && profileService.ActiveProfile.ImageSettings.DebayerImage && profileService.ActiveProfile.ImageSettings.UnlinkedStretch;
                processedImage = await processedImage.Stretch(
                    factor: profileService.ActiveProfile.ImageSettings.AutoStretchFactor,
                    blackClipping: profileService.ActiveProfile.ImageSettings.BlackClipping,
                    unlinked: unlinkedStretch);
            }

            if (detectStars) {
                processedImage = await processedImage.DetectStars(
                    annotateImage: profileService.ActiveProfile.ImageSettings.AnnotateImage,
                    sensitivity: profileService.ActiveProfile.ImageSettings.StarSensitivity,
                    noiseReduction: profileService.ActiveProfile.ImageSettings.NoiseReduction,
                    cancelToken: cancelToken,
                    progress: _progress);
            }
            _progress.Report(new ApplicationStatus() { Status = "" });
            return processedImage;
        }

        public CameraInfo CameraInfo {
            get => cameraInfo;
            set {
                cameraInfo = value;
                RaisePropertyChanged();
            }
        }

        public void UpdateDeviceInfo(CameraInfo cameraInfo) {
            CameraInfo = cameraInfo;
        }

        public void Dispose() {
            this.cameraMediator.RemoveConsumer(this);
        }
    }



    public class PixelPeep {
        public PixelPeep(double x, double y, ushort center, ushort min, ushort max, double mean) {
            X = x;
            Y = y;
            Center = center;
            Min = min;
            Max = max;
            Mean = mean;
        }

        public double X { get; }
        public double Y { get; }
        public ushort Center { get; }
        public ushort Min { get; }
        public ushort Max { get; }
        public double Mean { get; }
    }
}
