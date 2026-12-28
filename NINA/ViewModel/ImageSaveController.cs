#region "copyright"
/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors 

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/
#endregion "copyright"
using NINA.Core.Locale;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Core.Utility.Extensions;
using NINA.Core.Utility.Notification;
using NINA.Image.FileFormat;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.ViewModel.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.ViewModel;
using Nito.AsyncEx;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.ViewModel {

    public class ImageSaveController : BaseVM, IImageSaveController {
        private static readonly TimeSpan DiskFullNotificationThrottle = TimeSpan.FromMinutes(5);
        private IImageSaveMediator imageSaveMediator;
        private Task worker;
        private CancellationTokenSource workerCTS;
        private DateTime lastDiskFullNotificationUtc = DateTime.MinValue;

        public ImageSaveController(IProfileService profileService, IImageSaveMediator imageSaveMediator, IApplicationStatusMediator applicationStatusMediator) : base(profileService) {
            this.imageSaveMediator = imageSaveMediator;
            this.imageSaveMediator.RegisterHandler(this);
            this.applicationStatusMediator = applicationStatusMediator;

            // This queue size could be adjustable for systems with lots of memory available
            queue = new AsyncProducerConsumerQueue<PrepareSaveItem>(Properties.Settings.Default.SaveQueueSize);
            workerCTS = new CancellationTokenSource();
            worker = Task.Run(RunWorker);
        }

        private IApplicationStatusMediator applicationStatusMediator;
        private AsyncProducerConsumerQueue<PrepareSaveItem> queue;

        public event Func<object, BeforeImageSavedEventArgs, Task> BeforeImageSaved;
        public event Func<object, BeforeFinalizeImageSavedEventArgs, Task> BeforeFinalizeImageSaved;
        public event EventHandler<ImageSavedEventArgs> ImageSaved;
        public event Func<object, ImageSaveFailedEventArgs, Task> ImageSaveFailed;

        public async Task Enqueue(IImageData imageData, Task<IRenderedImage> prepareTask, IProgress<ApplicationStatus> progress, CancellationToken token) {
            using var mergedCts = CancellationTokenSource.CreateLinkedTokenSource(token, workerCTS.Token);
            Logger.Debug($"Enqueuing image to be saved with id {imageData.MetaData.Image.Id}");
            await queue.EnqueueAsync(new PrepareSaveItem(imageData, prepareTask, token), mergedCts.Token).ConfigureAwait(false);
        }

        private async Task RunWorker() {
            while (!workerCTS.IsCancellationRequested) {
                try {
                    await DoWork();
                } catch (Exception ex) {
                    // An error next to the save, for example while a message is shown, must not stop the images after this one
                    Logger.Error("The image save worker ran into an error", ex);
                }
            }
        }

        private async Task DoWork() {
            while (!workerCTS.IsCancellationRequested) {
                CancellationTokenSource writeTimeoutCts = null;
                PrepareSaveItem item = null;
                string patternTemplate = null;
                ImageSaveFailureStage failureStage = ImageSaveFailureStage.Unknown;
                try {
                    item = await queue.DequeueAsync(workerCTS.Token);
                    var swTotal = Stopwatch.StartNew();
                    var sw = Stopwatch.StartNew();

                    Logger.Debug($"Dequeuing image to be saved with id {item.Data.MetaData.Image.Id}");
                    workerCTS.Token.ThrowIfCancellationRequested();

                    // NOTE: Consider whether this should be configurable. 5 minutes for writing files should be exceptionally conservative
                    writeTimeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                    applicationStatusMediator.StatusUpdate(new ApplicationStatus() { Source = Loc.Instance["LblSave"], Status = Loc.Instance["LblSavingImage"] });

                    failureStage = ImageSaveFailureStage.BeforeImageSaved;
                    await (BeforeImageSaved?.InvokeAsync(this, new BeforeImageSavedEventArgs(item.Data, item.PrepareTask)) ?? Task.CompletedTask);

                    var beforeSaveTime = sw.Elapsed;
                    
                    sw = Stopwatch.StartNew();

                    writeTimeoutCts.Token.ThrowIfCancellationRequested();
                    var preparedData = await GetPreview(item);
                    var beforeFinalizeArgs = new BeforeFinalizeImageSavedEventArgs(preparedData);                    
                    failureStage = ImageSaveFailureStage.BeforeFinalizeImageSaved;
                    await (BeforeFinalizeImageSaved?.InvokeAsync(this, beforeFinalizeArgs) ?? Task.CompletedTask);

                    var beforeFinalizeImageSaveTime = sw.Elapsed;
                    sw = Stopwatch.StartNew();

                    var customPatterns = beforeFinalizeArgs.Patterns;
                    patternTemplate = profileService.ActiveProfile.ImageFileSettings.GetFilePattern(item.Data.MetaData.Image.ImageType);

                    failureStage = ImageSaveFailureStage.SaveToDisk;
                    string path = await Retry.Do(() => item.Data.SaveToDisk(new FileSaveInfo(profileService) { FilePattern = patternTemplate }, writeTimeoutCts.Token, false, customPatterns), TimeSpan.FromSeconds(1), 3);

                    var finalizeSaveTime = sw.Elapsed;
                    swTotal.Stop();
                    Logger.Info($"Successfully saved file at {path}. Duration Total: {swTotal.Elapsed}; BeforeSave: {beforeSaveTime}; BeforeFinalizeImageSaved: {beforeFinalizeImageSaveTime}; FinalizeSaveTime: {finalizeSaveTime}");


                    // Run this in a separate task to limit risk of deadlocks
                    _ = Task.Run(async () => {
                        try {
                            var stats = await item.Data.Statistics;
                            RaiseImageSaved(
                                  new ImageSavedEventArgs() {
                                      MetaData = item.Data.MetaData,
                                      PathToImage = new Uri(path),
                                      Image = preparedData?.Image,
                                      FileType = profileService.ActiveProfile.ImageFileSettings.FileType,
                                      Statistics = stats,
                                      StarDetectionAnalysis = item.Data.StarDetectionAnalysis,
                                      Duration = item.Data.MetaData.Image.ExposureTime,
                                      IsBayered = item.Data.Properties.IsBayered,
                                      Filter = item.Data.MetaData.FilterWheel.Filter
                                  }
                          );
                        } catch(OperationCanceledException) {
                        } catch(Exception ex) {
                            Logger.Error("ImageSaved event ran into an error", ex);

                        }
                    }, workerCTS.Token).ContinueWith(t => {
                        if (t.IsFaulted) {
                            Logger.Error("ImageSaved event ran into an error", t.Exception);
                        }
                    });
                } catch (OperationCanceledException ex) {
                    if (writeTimeoutCts?.IsCancellationRequested == true && item != null && !workerCTS.IsCancellationRequested) {
                        await ReportImageSaveFailed(CreateImageSaveFailedEventArgs(item, patternTemplate, ImageSaveFailureStage.SaveToDisk, ex));
                    }
                } catch (Exception ex) {
                    Logger.Error(ex);
                    if (item != null) {
                        var args = CreateImageSaveFailedEventArgs(item, patternTemplate, failureStage, ex);
                        await ReportImageSaveFailed(args);
                        if (ShouldShowFailureNotification(args)) {
                            Notification.ShowError(GetFailureNotificationMessage(args));
                        }
                    } else {
                        Notification.ShowError(ex.Message);
                    }
                } finally {
                    if (writeTimeoutCts?.IsCancellationRequested == true) {
                        Notification.ShowError(Loc.Instance["LblSaveFileFailed"]);
                        Logger.Error("Writing file timed out");
                    }
                    writeTimeoutCts?.Dispose();
                    applicationStatusMediator.StatusUpdate(new ApplicationStatus() { Source = Loc.Instance["LblSave"], Status = string.Empty });
                }
            }
        }

        private static async Task<IRenderedImage> GetPreview(PrepareSaveItem item) {
            int id = item.Data.MetaData.Image.Id;

            try {
                return await item.PrepareTask;
            } catch (OperationCanceledException) when (item.Token.IsCancellationRequested) {
                Logger.Warning($"The preparation of image {id} was cancelled. The image is not saved");
                throw;
            } catch (Exception ex) {
                Logger.Error($"The preview of image {id} failed. The image is saved without it", ex);
                return null;
            }
        }

        private void RaiseImageSaved(ImageSavedEventArgs args) {
            foreach (var handler in Delegate.EnumerateInvocationList(ImageSaved)) {
                try {
                    handler(this, args);
                } catch (OperationCanceledException) {
                } catch (Exception ex) {
                    Logger.Error("ImageSaved event ran into an error", ex);
                }
            }
        }

        private ImageSaveFailedEventArgs CreateImageSaveFailedEventArgs(PrepareSaveItem item, string filePattern, ImageSaveFailureStage failureStage, Exception exception) {
            return new ImageSaveFailedEventArgs(item.Data, profileService.ActiveProfile.ImageFileSettings.FilePath, filePattern, failureStage, exception);
        }

        private async Task ReportImageSaveFailed(ImageSaveFailedEventArgs args) {
            try {
                await (ImageSaveFailed?.InvokeAsync(this, args) ?? Task.CompletedTask);
            } catch (Exception ex) {
                Logger.Error("ImageSaveFailed event ran into an error", ex);
            }
        }

        private bool ShouldShowFailureNotification(ImageSaveFailedEventArgs args) {
            if (!args.IsDiskFull) {
                return true;
            }

            var now = DateTime.UtcNow;
            if (now - lastDiskFullNotificationUtc < DiskFullNotificationThrottle) {
                return false;
            }

            lastDiskFullNotificationUtc = now;
            return true;
        }

        private string GetFailureNotificationMessage(ImageSaveFailedEventArgs args) {
            var message = args.IsDiskFull
                ? Loc.Instance["LblSaveFileFailedDiskFull"]
                : Loc.Instance["LblSaveFileFailed"];

            if (string.IsNullOrWhiteSpace(args.Exception?.Message)) {
                return message;
            }

            return message + Environment.NewLine + args.Exception.Message;
        }

        public void Shutdown() {
            try { workerCTS?.Cancel(); } catch { }
            // Give the worker at most 1 minute to shutdown cleanly, writing any files remaining in the queue
            if (!worker.Wait(TimeSpan.FromMinutes(1))) {
                Logger.Error("Image save worker failed to cleanly shutdown");
            }
        }

        private class PrepareSaveItem {

            public PrepareSaveItem(IImageData data, Task<IRenderedImage> prepareTask, CancellationToken token) {
                Data = data;
                PrepareTask = prepareTask;
                Token = token;
            }

            public IImageData Data { get; }
            public Task<IRenderedImage> PrepareTask { get; }
            public CancellationToken Token { get; }
        }
    }
}
