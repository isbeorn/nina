#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using Moq;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using Nito.AsyncEx;
using NUnit.Framework;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Test.Sequencer.SequenceItem.Imaging {

    [TestFixture]
    [NonParallelizable]
    public class ImageProcessingQueueTest {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        private Mock<IImagingMediator> imagingMediator = null!;
        private Mock<IImageSaveMediator> imageSaveMediator = null!;
        private TaskCompletionSource queueHasSpace = null!;
        private CancellationToken previewToken;
        private int captured;
        private int saved;

        [SetUp]
        public void SetUp() {
            captured = 0;
            saved = 0;
            queueHasSpace = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var imageData = new Mock<IImageData>();
            imageData.SetupGet(x => x.MetaData).Returns(new ImageMetaData { Image = new ImageParameter { Id = 1 } });
            imageData.SetupGet(x => x.Statistics).Returns(new AsyncLazy<IImageStatistics>(() => Task.FromResult(Mock.Of<IImageStatistics>())));
            var exposureData = new Mock<IExposureData>();
            exposureData.SetupGet(x => x.MetaData).Returns(new ImageMetaData { Image = new ImageParameter { Id = 1 } });
            exposureData.Setup(x => x.ToImageData(It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<CancellationToken>()))
                .Returns((IProgress<ApplicationStatus> _, CancellationToken token) => token.IsCancellationRequested
                    ? Task.FromCanceled<IImageData>(token)
                    : Task.FromResult(imageData.Object));

            imagingMediator = new Mock<IImagingMediator>();
            imagingMediator
                .Setup(x => x.CaptureImage(It.IsAny<CaptureSequence>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<string>()))
                .Callback(() => Interlocked.Increment(ref captured))
                .ReturnsAsync(exposureData.Object);
            imagingMediator
                .Setup(x => x.PrepareImage(It.IsAny<IImageData>(), It.IsAny<PrepareImageParameters>(), It.IsAny<CancellationToken>()))
                .Callback((IImageData _, PrepareImageParameters _, CancellationToken token) => previewToken = token)
                .ReturnsAsync(Mock.Of<IRenderedImage>());

            imageSaveMediator = new Mock<IImageSaveMediator>();
            imageSaveMediator
                .Setup(x => x.Enqueue(It.IsAny<IImageData>(), It.IsAny<Task<IRenderedImage>>(), It.IsAny<IProgress<ApplicationStatus>>(), It.IsAny<CancellationToken>()))
                .Returns(async (IImageData _, Task<IRenderedImage> _, IProgress<ApplicationStatus> _, CancellationToken token) => {
                    await queueHasSpace.Task.WaitAsync(token);
                    Interlocked.Increment(ref saved);
                });
        }

        [TearDown]
        public void TearDown() {
            queueHasSpace.TrySetResult();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Execute_StoppedWhileImagesWait_StillSavesThem(bool isSubframe) {
            ISequenceItem item = CreateItem(isSubframe);
            using var stop = new CancellationTokenSource();
            await Execute(item, stop.Token).WaitAsync(Timeout);
            Task second = Execute(item, stop.Token);
            await Task.Delay(100);
            second.IsCompleted.Should().BeFalse("the next exposure must wait while saving cannot keep up");

            stop.Cancel();
            await WaitForEnd(second);
            queueHasSpace.SetResult();

            AssertSaved(2);
            previewToken.IsCancellationRequested.Should().BeFalse("the image is saved together with its preview");
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Execute_StoppedAndStartedAgain_DoesNotCollectMoreImages(bool isSubframe) {
            ISequenceItem item = CreateItem(isSubframe);
            await Execute(item).WaitAsync(Timeout);

            for (int i = 0; i < 3; i++) {
                using var stop = new CancellationTokenSource();
                Task stopped = Execute(item, stop.Token);
                await Task.Delay(50);
                stop.Cancel();
                await WaitForEnd(stopped);
            }

            captured.Should().Be(2, "one image is handed over and one waits for its turn");
            queueHasSpace.SetResult();
            await Execute(item).WaitAsync(Timeout);
            AssertSaved(3);
        }

        /// <summary>
        /// The images are processed in the background, after the instruction has finished.
        /// </summary>
        private void AssertSaved(int count) {
            SpinWait.SpinUntil(() => Volatile.Read(ref saved) >= count, Timeout);
            saved.Should().Be(count);
        }

        private static async Task WaitForEnd(Task stopped) {
            try {
                await stopped.WaitAsync(Timeout);
            } catch (OperationCanceledException) {
            }
        }

        private static Task Execute(ISequenceItem item, CancellationToken token = default) {
            return item switch {
                TakeExposure exposure => exposure.Execute(null, token),
                TakeSubframeExposure exposure => exposure.Execute(null, token),
                _ => throw new ArgumentException(null, nameof(item))
            };
        }

        private ISequenceItem CreateItem(bool isSubframe) {
            var profileService = Mock.Of<IProfileService>();
            var cameraMediator = new Mock<ICameraMediator>();
            cameraMediator.Setup(x => x.GetInfo()).Returns(new NINA.Equipment.Equipment.MyCamera.CameraInfo { Connected = true });

            return isSubframe
                ? new TakeSubframeExposure(profileService, cameraMediator.Object, imagingMediator.Object, imageSaveMediator.Object, Mock.Of<IImageHistoryVM>()) { Binning = new BinningMode(1, 1) }
                : new TakeExposure(profileService, cameraMediator.Object, imagingMediator.Object, imageSaveMediator.Object, Mock.Of<IImageHistoryVM>()) { Binning = new BinningMode(1, 1) };
        }
    }
}
