#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Profile.Interfaces;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Core.Utility;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.Image;
using NINA.Image.ImageAnalysis;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.ViewModel;
using NINA.Core.Locale;
using NINA.Image.Interfaces;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NINA.ViewModel {

    internal partial class ThumbnailVM : DockableVM, IThumbnailVM {

        public ThumbnailVM(IProfileService profileService, IImagingMediator imagingMediator, IImageSaveMediator imageSaveMediator, IImageDataFactory imageDataFactory) : base(profileService) {
            Title = Loc.Instance["LblImageHistory"];
            ImageGeometry = (GeometryGroup)System.Windows.Application.Current.Resources["HistorySVG"];
            Thumbnails = new ObservableLimitedSizedStack<Thumbnail>(50);

            this.imagingMediator = imagingMediator;
            this.imageSaveMediator = imageSaveMediator;
            this.imageDataFactory = imageDataFactory;

            this.imageSaveMediator.ImageSaved += ImageSaveMediator_ImageSaved;
            this.imagingMediator.ImagePrepared += ImagingMediator_ImagePrepared;

            SelectCommand = new AsyncRelayCommand<Thumbnail>(SelectImage);
            GradeImageCommand = new AsyncRelayCommand<Thumbnail>(GradeImage);
        }

        [ObservableProperty]
        private Thumbnail selectedThumbnail;

        [ObservableProperty]
        private ObservableLimitedSizedStack<Thumbnail> thumbnails;

        /// <summary>
        /// The content of <see cref="Thumbnails"/> for the view. <see cref="Thumbnails"/> reports every change as a reset,
        /// for which a list control creates all of its items again.
        /// </summary>
        public ObservableCollection<Thumbnail> ThumbnailItems { get; } = [];

#pragma warning disable CS0612 // The obsolete list type is part of IThumbnailVM
        partial void OnThumbnailsChanged(ObservableLimitedSizedStack<Thumbnail> oldValue, ObservableLimitedSizedStack<Thumbnail> newValue) {
#pragma warning restore CS0612
            if (oldValue != null) {
                oldValue.CollectionChanged -= Thumbnails_CollectionChanged;
            }

            if (newValue != null) {
                newValue.CollectionChanged += Thumbnails_CollectionChanged;
            }

            UpdateThumbnailItems(newValue);
        }

        private void Thumbnails_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e) {
            UpdateThumbnailItems((IEnumerable<Thumbnail>)sender);
        }

        private void UpdateThumbnailItems(IEnumerable<Thumbnail> source) {
            // The event is raised under the write lock of the source, where only the enumerator can be used.
            var content = new List<Thumbnail>();
            if (source != null) {
                foreach (var thumbnail in source) {
                    content.Add(thumbnail);
                }
            }

            latestThumbnails = content;

            if (_dispatcher.CheckAccess()) {
                ShowLatestThumbnails();
            } else {
                _dispatcher.BeginInvoke(ShowLatestThumbnails);
            }
        }

        // Replaced as a whole and never changed, so that a delayed call shows the current content.
        private volatile List<Thumbnail> latestThumbnails = [];

        private void ShowLatestThumbnails() {
            var latest = latestThumbnails;

            for (int i = 0; i < latest.Count; i++) {
                while (i < ThumbnailItems.Count && ThumbnailItems[i] != latest[i]) {
                    ThumbnailItems.RemoveAt(i);
                }

                if (i == ThumbnailItems.Count) {
                    ThumbnailItems.Add(latest[i]);
                }
            }

            while (ThumbnailItems.Count > latest.Count) {
                ThumbnailItems.RemoveAt(ThumbnailItems.Count - 1);
            }
        }

        private void ImagingMediator_ImagePrepared(object sender, ImagePreparedEventArgs e) {
            // When images that aren't saved are taken, they replace the the image shown. This unselects whatever is currently highlighted.
            // If the file is saved, it'll be captured later in the AddThumbnail callback
            SelectedThumbnail = null;
        }

        private Task<bool> GradeImage(Thumbnail arg) {
            return Task.Run(async () => {
                if (arg is not null) {
                    var selected = arg;
                    //Order is from "" -> "BAD" -> ""
                    switch (selected.Grade) {
                        case "": {
                                return await selected.ChangeGrade("BAD");
                            }
                        case "BAD": {
                                return await selected.ChangeGrade("");
                            }
                    }
                    return true;
                }
                return false;
            });
        }

        private void ImageSaveMediator_ImageSaved(object sender, ImageSavedEventArgs e) {
            if (e.Image == null) {
                return;
            }

            // One after the other, so that thumbnails keep the order in which the images were saved.
            lock (thumbnailQueueLock) {
                thumbnailQueue = thumbnailQueue.ContinueWith(
                    _ => AddThumbnail(e),
                    CancellationToken.None,
                    TaskContinuationOptions.None,
                    TaskScheduler.Default);
            }
        }

        private Dispatcher _dispatcher = System.Windows.Application.Current.Dispatcher;

        private void AddThumbnail(ImageSavedEventArgs msg) {
            try {
                // Frozen images have no owner, others can only be read by the thread that owns them.
                var thumbnail = msg.Image.CheckAccess()
                    ? CreateThumbnail(msg)
                    : _dispatcher.Invoke(() => CreateThumbnail(msg));

                _dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() => {
                    try {
                        Thumbnails.Add(thumbnail);
                        SelectedThumbnail = thumbnail;
                    } catch (Exception ex) {
                        Logger.Error(ex);
                    }
                }));
            } catch (Exception ex) {
                Logger.Error(ex);
            }
        }

        private Thumbnail CreateThumbnail(ImageSavedEventArgs msg) {
            var factor = 100 / msg.Image.Width;

            return new Thumbnail(imageDataFactory) {
                ThumbnailImage = CreateResizedImage(msg.Image, (int)(msg.Image.Width * factor), (int)(msg.Image.Height * factor)),
                ImagePath = msg.PathToImage,
                FileType = msg.FileType,
                Duration = msg.Duration,
                ImageStatistics = msg.Statistics,
                StarDetectionAnalysis = msg.StarDetectionAnalysis,
                Filter = msg.Filter,
                IsBayered = msg.IsBayered
            };
        }

        internal static BitmapSource CreateResizedImage(BitmapSource image, int width, int height) {
            // While the image panel is hidden, nothing else needs a display copy of the full frame.
            if (!DisplayBitmap.IsCopyExpected(image) && FrameReduction.CanReduce(image, width, height)) {
                return FrameReduction.Create(image, width, height);
            }

            // Scaling 8 bit pixels is much faster.
            var source = DisplayBitmap.Get(image);
            var scale = new ScaleTransform((double)width / source.PixelWidth, (double)height / source.PixelHeight);
            var scaled = new FormatConvertedBitmap(new TransformedBitmap(source, scale), PixelFormats.Pbgra32, null, 0);
            return BitmapCopy.Create(scaled, dpi: 96);
        }

        private readonly Lock thumbnailQueueLock = new();
        private Task thumbnailQueue = Task.CompletedTask;

        private readonly IImagingMediator imagingMediator;
        private readonly IImageSaveMediator imageSaveMediator;
        private readonly IImageDataFactory imageDataFactory;

        public ICommand SelectCommand { get; set; }
        public ICommand GradeImageCommand { get; set; }

        private async Task<bool> SelectImage(Thumbnail thumbnail) {
            var iarr = await thumbnail.LoadOriginalImage(profileService);
            if (iarr != null) {
                iarr.SetImageStatistics(thumbnail.ImageStatistics);
                iarr.StarDetectionAnalysis = thumbnail.StarDetectionAnalysis;

                await imagingMediator.PrepareImage(iarr, new PrepareImageParameters(detectStars: false), CancellationToken.None);
                SelectedThumbnail = thumbnail;
                return true;
            } else {
                return false;
            }
        }
    }
}