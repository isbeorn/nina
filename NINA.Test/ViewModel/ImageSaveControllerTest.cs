#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using Moq;
using NINA.Core.Model;
using NINA.Image.FileFormat;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.ViewModel;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NUnit.Framework;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Test.ViewModel {

    [TestFixture]
    public class ImageSaveControllerTest {

        [Test]
        public async Task SaveFailure_RaisesImageSaveFailedEventAfterRetries() {
            Mock<IProfileService> profileService = new Mock<IProfileService>();
            Mock<IImageSaveMediator> imageSaveMediator = new Mock<IImageSaveMediator>();
            Mock<IApplicationStatusMediator> applicationStatusMediator = new Mock<IApplicationStatusMediator>();
            Mock<IImageData> imageData = new Mock<IImageData>();
            Mock<IRenderedImage> renderedImage = new Mock<IRenderedImage>();
            ImageMetaData metaData = new ImageMetaData { Image = new ImageParameter { Id = 42, ImageType = "LIGHT" } };
            IOException saveException = new IOException("disk full", unchecked((int)0x80070070));
            TaskCompletionSource<ImageSaveFailedEventArgs> failure = new TaskCompletionSource<ImageSaveFailedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
            NINA.Profile.Profile profile = new NINA.Profile.Profile();
            profile.ImageFileSettings.FilePath = TestContext.CurrentContext.TestDirectory;

            profileService.SetupGet(x => x.ActiveProfile).Returns(profile);
            imageData.SetupGet(x => x.MetaData).Returns(metaData);
            imageData
                .Setup(x => x.SaveToDisk(It.IsAny<FileSaveInfo>(), It.IsAny<CancellationToken>(), false, It.IsAny<System.Collections.Generic.IList<ImagePattern>>()))
                .ThrowsAsync(saveException);

            ImageSaveController sut = new ImageSaveController(profileService.Object, imageSaveMediator.Object, applicationStatusMediator.Object);
            IImageSaveController saveController = sut;
            saveController.ImageSaveFailed += (sender, args) => {
                failure.TrySetResult(args);
                return Task.CompletedTask;
            };

            try {
                await sut.Enqueue(imageData.Object, Task.FromResult(renderedImage.Object), default, CancellationToken.None);

                ImageSaveFailedEventArgs args = await failure.Task.WaitAsync(TimeSpan.FromSeconds(10));

                args.Image.Should().BeSameAs(imageData.Object);
                args.MetaData.Should().BeSameAs(metaData);
                args.Exception.Should().BeOfType<AggregateException>()
                    .Which.InnerExceptions.Should().OnlyContain(ex => ex == saveException);
                args.FailureStage.Should().Be(ImageSaveFailureStage.SaveToDisk);
                args.IsDiskFull.Should().BeTrue();
                imageData.Verify(
                    x => x.SaveToDisk(It.IsAny<FileSaveInfo>(), It.IsAny<CancellationToken>(), false, It.IsAny<System.Collections.Generic.IList<ImagePattern>>()),
                    Times.Exactly(3));
            } finally {
                sut.Shutdown();
                profile.Dispose();
            }
        }

        [Test]
        public async Task FailedPreview_SavesTheImageAndRaisesTheSaveEventsWithoutThePreview() {
            using var context = new SaveContext();
            var steps = new ConcurrentQueue<string>();
            var saved = new TaskCompletionSource<ImageSavedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
            context.Writing = _ => steps.Enqueue("Write");
            context.Controller.BeforeImageSaved += (_, _) => {
                steps.Enqueue("BeforeImageSaved");
                return Task.CompletedTask;
            };
            context.Controller.BeforeFinalizeImageSaved += (_, args) => {
                steps.Enqueue(args.Image == null ? "BeforeFinalizeImageSaved without preview" : "BeforeFinalizeImageSaved");
                return Task.CompletedTask;
            };
            context.Controller.ImageSaveFailed += (_, _) => {
                steps.Enqueue("ImageSaveFailed");
                return Task.CompletedTask;
            };
            context.Controller.ImageSaved += (_, args) => {
                steps.Enqueue("ImageSaved");
                saved.TrySetResult(args);
            };

            await context.Enqueue(1, Task.FromException<IRenderedImage>(new OutOfMemoryException()));
            ImageSavedEventArgs result = await saved.Task.WaitAsync(TimeSpan.FromSeconds(10));

            result.MetaData.Image.Id.Should().Be(1);
            result.Image.Should().BeNull();
            steps.Should().Equal("BeforeImageSaved", "BeforeFinalizeImageSaved without preview", "Write", "ImageSaved");
        }

        [Test]
        public async Task ThrowingHandlers_DoNotPreventTheSaveOfThisAndTheNextImage() {
            using var context = new SaveContext();
            var saved = new BlockingCollection<int>();
            context.Controller.BeforeImageSaved += (_, _) => throw new InvalidOperationException("before");
            context.Controller.BeforeFinalizeImageSaved += (_, args) => Task.FromResult(args.Image.Image);
            context.Controller.ImageSaved += (_, args) => _ = args.Image.Width;
            context.Controller.ImageSaved += (_, args) => saved.Add(args.MetaData.Image.Id);

            await context.Enqueue(1, Task.FromException<IRenderedImage>(new OutOfMemoryException()));
            await context.Enqueue(2, Task.FromException<IRenderedImage>(new OutOfMemoryException()));

            var ids = new List<int>();
            for (int i = 0; i < 2; i++) {
                saved.TryTake(out int id, TimeSpan.FromSeconds(10)).Should().BeTrue("a handler that fails must not keep the handlers after it from running");
                ids.Add(id);
            }

            ids.Should().BeEquivalentTo(new[] { 1, 2 });
            context.Written.Should().Equal(1, 2);
        }

        [Test]
        public async Task ErrorWhileUpdatingTheStatus_DoesNotStopTheQueue() {
            using var context = new SaveContext();
            var saved = new BlockingCollection<int>();
            int remainingErrors = 1;
            context.StatusCleared = () => {
                if (Interlocked.Decrement(ref remainingErrors) == 0) {
                    throw new InvalidOperationException("status");
                }
            };
            context.Controller.ImageSaved += (_, args) => saved.Add(args.MetaData.Image.Id);

            await context.Enqueue(1, Task.FromResult(Mock.Of<IRenderedImage>()));
            saved.TryTake(out _, TimeSpan.FromSeconds(10)).Should().BeTrue();
            await context.Enqueue(2, Task.FromResult(Mock.Of<IRenderedImage>()));

            saved.TryTake(out int id, TimeSpan.FromSeconds(10)).Should().BeTrue("the images after an error must still be saved");
            id.Should().Be(2);
        }

        [Test]
        public async Task CancelledPreview_SkipsTheImageAndContinuesWithTheNext() {
            using var context = new SaveContext();
            var saved = new BlockingCollection<int>();
            context.Controller.ImageSaved += (_, args) => saved.Add(args.MetaData.Image.Id);
            using var stop = new CancellationTokenSource();
            var preview = new TaskCompletionSource<IRenderedImage>();

            await context.Enqueue(1, preview.Task, stop.Token);
            stop.Cancel();
            preview.SetCanceled(stop.Token);
            await context.Enqueue(2, Task.FromResult(Mock.Of<IRenderedImage>()));

            saved.TryTake(out int id, TimeSpan.FromSeconds(10)).Should().BeTrue();
            id.Should().Be(2);
            context.Written.Should().Equal(2);
        }

        [Test]
        public async Task PreviewWithATimeout_SavesTheImageWithoutThePreview() {
            using var context = new SaveContext();
            using var caller = new CancellationTokenSource();
            var saved = new BlockingCollection<ImageSavedEventArgs>();
            context.Controller.ImageSaved += (_, args) => saved.Add(args);

            await context.Enqueue(1, Task.FromException<IRenderedImage>(new TaskCanceledException("timeout")), caller.Token);

            saved.TryTake(out ImageSavedEventArgs? args, TimeSpan.FromSeconds(10)).Should().BeTrue();
            args!.Image.Should().BeNull();
            context.Written.Should().Equal(1);
        }

        private sealed class SaveContext : IDisposable {
            private readonly IProfileService profileService;

            public SaveContext() {
                var settings = new NINA.Profile.ImageFileSettings { FilePath = Path.GetTempPath(), FilePattern = "probe" };
                var profile = Mock.Of<IProfile>(x => x.ImageFileSettings == settings);
                profileService = Mock.Of<IProfileService>(x => x.ActiveProfile == profile);

                var status = new Mock<IApplicationStatusMediator>();
                status.Setup(x => x.StatusUpdate(It.IsAny<ApplicationStatus>())).Callback<ApplicationStatus>(value => {
                    if (value.Status == string.Empty) {
                        StatusCleared?.Invoke();
                    }
                });

                Controller = new ImageSaveController(profileService, Mock.Of<IImageSaveMediator>(), status.Object);
            }

            public ImageSaveController Controller { get; }

            public Action? StatusCleared { get; set; }

            public Action<int>? Writing { get; set; }

            public ConcurrentQueue<int> Written { get; } = new ConcurrentQueue<int>();

            public Task Enqueue(int id, Task<IRenderedImage> prepareTask, CancellationToken token = default) {
                var image = new Mock<IImageData>();
                image.SetupGet(x => x.MetaData).Returns(new ImageMetaData { Image = new ImageParameter { Id = id, ImageType = "LIGHT" } });
                image.SetupGet(x => x.Properties).Returns(new ImageProperties(2, 2, 16, false, 0, 0));
                image.SetupGet(x => x.Statistics).Returns(new Nito.AsyncEx.AsyncLazy<IImageStatistics>(() => Task.FromResult(Mock.Of<IImageStatistics>())));
                image.Setup(x => x.SaveToDisk(It.IsAny<FileSaveInfo>(), It.IsAny<CancellationToken>(), false, It.IsAny<IList<ImagePattern>>()))
                    .Returns(() => {
                        Writing?.Invoke(id);
                        Written.Enqueue(id);
                        return Task.FromResult(Path.Combine(Path.GetTempPath(), $"probe{id}.fit"));
                    });

                return Controller.Enqueue(image.Object, prepareTask, null, token);
            }

            public void Dispose() {
                Controller.Shutdown();
            }
        }
    }
}
