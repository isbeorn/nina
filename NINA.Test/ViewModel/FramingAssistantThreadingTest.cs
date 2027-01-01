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
using NINA.Astrometry;
using NINA.Astrometry.Interfaces;
using NINA.Core.Enum;
using NINA.Core.Utility.Notification;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Interfaces.Mediator;
using NINA.ViewModel.FramingAssistant;
using NINA.WPF.Base.Behaviors;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.SkySurvey;
using NUnit.Framework;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ProfileModel = NINA.Profile.Profile;

namespace NINA.Test.ViewModel {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class FramingAssistantThreadingTest {

        [TestCase(false)]
        [TestCase(true)]
        public void SetCoordinates_MapInteractionUsesUiOwnedRenderer(bool callFromBackgroundThread) {
            EnsureApplication();
            SynchronizationContext? previousSynchronizationContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherSynchronizationContext(Application.Current!.Dispatcher));
            string cachePath = Path.Combine(
                TestContext.CurrentContext.WorkDirectory,
                $"FramingAssistantThreadingTest-{Guid.NewGuid():N}");
            Directory.CreateDirectory(cachePath);

            SkyMapRasterRenderer? renderer = null;
            FramingAssistantVM? sut = null;
            try {
                ProfileModel profile = CreateProfile(cachePath);
                Mock<IProfileService> profileService = new Mock<IProfileService>();
                profileService.SetupGet(x => x.ActiveProfile).Returns(profile);

                sut = CreateViewModel(profileService.Object);
                Mock<ISkyMapAnnotator> annotator = CreateAnnotator(
                    () => renderer = new SkyMapRasterRenderer(100, 100),
                    () => RenderEmptyScene(renderer!));
                ReplaceAnnotator(sut, annotator.Object);
                sut.SkySurveyFactory = CreateSkySurveyFactory();
                sut.BoundWidth = 100;
                sut.BoundHeight = 100;

                Coordinates coordinates = new Coordinates(333.7, 73.4, Epoch.J2000, Coordinates.RAType.Degrees);
                DeepSkyObject dso = new DeepSkyObject("API target", coordinates, profile.AstrometrySettings.Horizon);
                Task<bool> setCoordinatesTask = callFromBackgroundThread
                    ? Task.Run(() => sut.SetCoordinates(dso))
                    : sut.SetCoordinates(dso);

                PumpDispatcherUntilCompleted(setCoordinatesTask);
                setCoordinatesTask.GetAwaiter().GetResult().Should().BeTrue();
                renderer.Should().NotBeNull();

                Action interact = () => {
                    sut.MouseWheelCommand.Execute(new MouseWheelResult { Delta = 1 });
                    sut.MouseWheelCommand.Execute(new MouseWheelResult { Delta = -1 });
                    sut.DragStartCommand.Execute(null);
                    sut.DragMoveCommand.Execute(new DragResult { Mode = DragMode.Move, Delta = new Vector(5, -3) });
                    sut.DragStopCommand.Execute(null);
                };

                interact.Should().NotThrow();
            } finally {
                sut?.Dispose();
                renderer?.Dispose();
                try {
                    Directory.Delete(cachePath, recursive: true);
                } catch {
                }
                SynchronizationContext.SetSynchronizationContext(previousSynchronizationContext);
            }
        }

        [Test]
        public void LoadImage_SaveInOfflineCache_EncodesOnAWorkerAndAddsTheCompleteEntry() {
            using RecordedImage image = new RecordedImage(700, 500);

            RunWithOfflineCache(image.Image, (sut, cachePath) => {
                PumpDispatcherUntilCompleted(sut.LoadImageCommand.ExecuteAsync(null));

                image.ReadingThreads.Should().NotBeEmpty();
                image.ReadingThreads.Should().NotContain(Environment.CurrentManagedThreadId, "encoding must not block the UI thread");
                sut.ImageParameter.Image.Should().BeSameAs(image.Image);
                System.Xml.Linq.XElement entry = sut.Cache.Cache.Elements("Image").Should().ContainSingle().Subject;
                sut.SelectedImageCacheInfo.Should().BeSameAs(entry);
                Directory.GetFiles(cachePath, "*.jpg").Should().HaveCount(4);
            });
        }

        /// <summary>
        /// WPF never releases a tree when the view binds to its elements.
        /// </summary>
        [Test]
        public void SettingsChanged_ReleasesTheOldListOfCachedImages() {
            using RecordedImage image = new RecordedImage(700, 500);

            RunWithOfflineCache(image.Image, (sut, cachePath) => {
                ListView view = new ListView { DataContext = sut };
                view.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(sut.CachedImages)));
                PumpDispatcherUntilCompleted(sut.LoadImageCommand.ExecuteAsync(null));
                view.Items.Cast<object>().Should().Equal(sut.SelectedImageCacheInfo);

                WeakReference[] oldTrees = ReloadCache(sut);
                PumpDispatcherUntilCompleted(Task.Delay(100));
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();

                oldTrees.Should().OnlyContain(x => !x.IsAlive);
                view.Items.Cast<object>().Should().Equal(sut.ImageCacheInfo.Elements("Image"));

                sut.DeleteCacheEntryCommand.Execute(view.Items[0]);
                view.Items.Count.Should().Be(0);
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference[] ReloadCache(FramingAssistantVM sut) {
            WeakReference[] oldTrees = new WeakReference[5];

            for (int i = 0; i < oldTrees.Length; i++) {
                oldTrees[i] = new WeakReference(sut.ImageCacheInfo);
                sut.ActiveProfile.ApplicationSettings.DevicePollingInterval++;
            }

            // The mock of the annotator keeps the first one
            return oldTrees[1..];
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LoadImage_WhileTheCacheFileIsEncoded_TheEntryDoesNotExist(bool cancel) {
            using ManualResetEventSlim continueEncoding = new ManualResetEventSlim();
            using RecordedImage image = new RecordedImage(700, 500, () => {
                // Ends the test when the UI thread itself encodes
                if (!continueEncoding.Wait(TimeSpan.FromSeconds(5))) {
                    throw new TimeoutException();
                }
            });

            RunWithOfflineCache(image.Image, (sut, cachePath) => {
                Task load = sut.LoadImageCommand.ExecuteAsync(null);
                PumpDispatcherUntil(() => !image.ReadingThreads.IsEmpty);

                load.IsCompleted.Should().BeFalse();
                sut.Cache.Cache.Elements("Image").Should().BeEmpty();
                Directory.GetFiles(cachePath, "*.jpg").Should().BeEmpty();

                // Neither the user nor a second load can meet a half written file
                sut.Cache.Clear();
                if (cancel) {
                    sut.CancelLoadImageCommand.Execute(null);
                }
                continueEncoding.Set();
                PumpDispatcherUntilCompleted(load);

                sut.Cache.Cache.Elements("Image").Should().HaveCount(cancel ? 0 : 1);
                Directory.GetFiles(cachePath, "*.jpg").Should().HaveCount(cancel ? 0 : 4);
                (sut.ImageParameter == null).Should().Be(cancel);
            });
        }

        [Test]
        public void LoadImage_SourceChangesDuringTheEncoding_KeepsTheSourceOfTheImage() {
            using ManualResetEventSlim continueEncoding = new ManualResetEventSlim();
            using RecordedImage image = new RecordedImage(700, 500, () => continueEncoding.Wait(TimeSpan.FromSeconds(5)));

            RunWithOfflineCache(image.Image, (sut, cachePath) => {
                Task load = sut.LoadImageCommand.ExecuteAsync(null);
                PumpDispatcherUntil(() => !image.ReadingThreads.IsEmpty);

                sut.FramingAssistantSource = SkySurveySource.SKYATLAS;
                continueEncoding.Set();
                PumpDispatcherUntilCompleted(load);

                sut.ImageParameter.Image.Should().BeSameAs(image.Image);
                Mock.Get(sut.SkyMapAnnotator).VerifySet(x => x.DynamicFoV = true, Times.Never);
                sut.Cache.Cache.Elements("Image").Should().ContainSingle();
                Directory.GetFiles(cachePath, "*.jpg").Should().HaveCount(4);
            });
        }

        [Test]
        public void LoadImage_ImageBelongsToADecoderOfTheUIThread_AddsTheEntry() {
            using RecordedImage image = new RecordedImage(700, 500);

            RunWithOfflineCache(image.Frame, (sut, cachePath) => {
                PumpDispatcherUntilCompleted(sut.LoadImageCommand.ExecuteAsync(null));

                sut.ImageParameter.Image.Should().BeSameAs(image.Frame);
                sut.Cache.Cache.Elements("Image").Should().ContainSingle();
                Directory.GetFiles(cachePath, "*.jpg").Should().HaveCount(4);
            });
        }

        [Test]
        public void LoadImage_EncodingFails_ShowsTheImageAndAddsNoEntry() {
            using RecordedImage image = new RecordedImage(700, 500, () => throw new IOException("Encoding failed"));

            RunWithOfflineCache(image.Image, (sut, cachePath) => {
                PumpDispatcherUntilCompleted(sut.LoadImageCommand.ExecuteAsync(null));

                sut.ImageParameter.Image.Should().BeSameAs(image.Image);
                sut.Cache.Cache.Elements("Image").Should().BeEmpty();
                Directory.GetFiles(cachePath, "*.jpg").Should().BeEmpty();
            });
        }

        private static void RunWithOfflineCache(BitmapSource image, Action<FramingAssistantVM, string> test) {
            EnsureApplication();
            SynchronizationContext? previousSynchronizationContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Application.Current!.Dispatcher));
            string cachePath = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"FramingAssistantThreadingTest-{Guid.NewGuid():N}");
            Directory.CreateDirectory(cachePath);
            FieldInfo notificationManager = typeof(Notification).GetField("manager", BindingFlags.Static | BindingFlags.NonPublic)!;
            object? previousManager = notificationManager.GetValue(null);

            FramingAssistantVM? sut = null;
            try {
                // Toasts need the resources of the running application
                notificationManager.SetValue(null, null);
                ProfileModel profile = CreateProfile(cachePath);
                profile.FramingAssistantSettings.SaveImageInOfflineCache = true;
                Mock<IProfileService> profileService = new Mock<IProfileService>();
                profileService.SetupGet(x => x.ActiveProfile).Returns(profile);
                sut = CreateViewModel(profileService.Object);
                PumpDispatcherUntil(() => sut.Cache != null);
                ReplaceAnnotator(sut, CreateAnnotator(() => { }, () => { }).Object);
                sut.SkySurveyFactory = CreateSkySurveyFactory(image);
                sut.FramingAssistantSource = SkySurveySource.NASA;

                test(sut, cachePath);
            } finally {
                sut?.Dispose();
                notificationManager.SetValue(null, previousManager);
                try {
                    Directory.Delete(cachePath, recursive: true);
                } catch {
                }
                SynchronizationContext.SetSynchronizationContext(previousSynchronizationContext);
            }
        }

        private static BitmapSource CreateNoiseImage(int width, int height) {
            byte[] pixels = new byte[width * height * 4];
            new Random(1).NextBytes(pixels);
            BitmapSource image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
            image.Freeze();
            return image;
        }

        private static Mock<ISkyMapAnnotator> CreateAnnotator(
            Action initializeRenderer,
            Action render) {
            Coordinates center = new Coordinates(333.7, 73.4, Epoch.J2000, Coordinates.RAType.Degrees);
            ViewportFoV viewport = new ViewportFoV(center, 5, 100, 100, 0);
            Mock<ISkyMapAnnotator> annotator = new Mock<ISkyMapAnnotator>();
            annotator.SetupGet(x => x.DynamicFoV).Returns(true);
            annotator.SetupGet(x => x.ViewportFoV).Returns(viewport);
            annotator.SetupGet(x => x.Projection).Returns((SkyMapViewportProjection)null!);
            annotator.Setup(x => x.ChangeFoV(It.IsAny<double>())).Returns(viewport);
            annotator.Setup(x => x.ShiftViewport(It.IsAny<Vector>())).Returns(center);
            annotator.Setup(x => x.Initialize(
                    It.IsAny<Coordinates>(),
                    It.IsAny<double>(),
                    It.IsAny<double>(),
                    It.IsAny<double>(),
                    It.IsAny<double>(),
                    It.IsAny<CacheSkySurvey>(),
                    It.IsAny<CancellationToken>()))
                .Callback(initializeRenderer)
                .Returns(Task.CompletedTask);
            annotator.Setup(x => x.UpdateSkyMap()).Callback(render);
            annotator.Setup(x => x.EndInteraction()).Callback(render);
            return annotator;
        }

        private static ProfileModel CreateProfile(string cachePath) {
            ProfileModel profile = new ProfileModel();
            profile.ApplicationSettings.SkySurveyCacheDirectory = cachePath;
            profile.FramingAssistantSettings.LastSelectedImageSource = SkySurveySource.NASA;
            profile.FramingAssistantSettings.FieldOfView = 5;
            profile.FramingAssistantSettings.CameraWidth = 1000;
            profile.FramingAssistantSettings.CameraHeight = 800;
            profile.CameraSettings.PixelSize = 3.76;
            profile.TelescopeSettings.FocalLength = 500;
            return profile;
        }

        private static ISkySurveyFactory CreateSkySurveyFactory(BitmapSource? customImage = null) {
            byte[] pixels = new byte[100 * 100 * 4];
            BitmapSource image = BitmapSource.Create(
                100,
                100,
                96,
                96,
                PixelFormats.Bgra32,
                null,
                pixels,
                100 * 4);
            image.Freeze();
            SkySurveyImage surveyImage = new SkySurveyImage {
                Coordinates = new Coordinates(333.7, 73.4, Epoch.J2000, Coordinates.RAType.Degrees),
                FoVHeight = 300,
                FoVWidth = 300,
                Name = "Survey image",
                Source = "NASASkySurvey",
                Image = customImage ?? image,
                Rotation = 0
            };
            Mock<ISkySurvey> survey = new Mock<ISkySurvey>();
            survey.Setup(x => x.GetImage(
                    It.IsAny<string>(),
                    It.IsAny<Coordinates>(),
                    It.IsAny<double>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<IProgress<int>>()))
                .ReturnsAsync(surveyImage);
            Mock<ISkySurveyFactory> factory = new Mock<ISkySurveyFactory>();
            factory.Setup(x => x.Create(SkySurveySource.NASA)).Returns(survey.Object);
            return factory.Object;
        }

        private static FramingAssistantVM CreateViewModel(IProfileService profileService) {
            return new FramingAssistantVM(
                profileService,
                Mock.Of<ICameraMediator>(),
                Mock.Of<ITelescopeMediator>(),
                Mock.Of<IApplicationStatusMediator>(),
                Mock.Of<INighttimeCalculator>(),
                Mock.Of<IPlanetariumFactory>(),
                Mock.Of<ISequenceMediator>(),
                Mock.Of<IApplicationMediator>(),
                Mock.Of<IDeepSkyObjectSearchVM>(),
                Mock.Of<IImagingMediator>(),
                Mock.Of<IFilterWheelMediator>(),
                Mock.Of<IGuiderMediator>(),
                Mock.Of<IRotatorMediator>(),
                Mock.Of<IDomeMediator>(),
                Mock.Of<IDomeFollower>(),
                Mock.Of<IImageDataFactory>(),
                Mock.Of<IWindowServiceFactory>());
        }

        private static void EnsureApplication() {
            Application app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Dispatcher.CheckAccess().Should().BeTrue();
        }

        private static void PumpDispatcherUntilCompleted(Task task) {
            PumpDispatcherUntil(() => task.IsCompleted);
        }

        private static void PumpDispatcherUntil(Func<bool> condition) {
            Stopwatch timeout = Stopwatch.StartNew();
            while (!condition()) {
                if (timeout.Elapsed > TimeSpan.FromSeconds(10)) {
                    throw new TimeoutException("The Framing Assistant coordinate update did not complete.");
                }
                DispatcherFrame frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(
                    DispatcherPriority.ApplicationIdle,
                    new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
        }

        private static void RenderEmptyScene(SkyMapRasterRenderer renderer) {
            renderer.Should().NotBeNull();
            SkyMapScene scene = new SkyMapScene([], [], [], [], []);
            renderer.Render(scene, [], null);
        }

        private static void ReplaceAnnotator(FramingAssistantVM sut, ISkyMapAnnotator replacement) {
            FieldInfo field = typeof(FramingAssistantVM).GetField(
                "skyMapAnnotator",
                BindingFlags.Instance | BindingFlags.NonPublic)!;
            ((ISkyMapAnnotator?)field.GetValue(sut))?.Dispose();
            field.SetValue(sut, replacement);
        }

        /// <summary>
        /// An image that is read from its stream each time its pixels are needed
        /// </summary>
        private sealed class RecordedImage : MemoryStream {
            private readonly Action? beforeRead;

            public RecordedImage(int width, int height, Action? beforeRead = null) {
                BmpBitmapEncoder encoder = new BmpBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(CreateNoiseImage(width, height)));
                encoder.Save(this);
                Position = 0;
                Frame = BitmapDecoder.Create(this, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None).Frames[0];
                Image = new CroppedBitmap(Frame, new Int32Rect(0, 0, width, height));
                Image.Freeze();
                ReadingThreads.Clear();
                this.beforeRead = beforeRead;
            }

            public BitmapFrame Frame { get; }

            public BitmapSource Image { get; }

            public ConcurrentQueue<int> ReadingThreads { get; } = [];

            public override int Read(byte[] buffer, int offset, int count) {
                ReadingThreads.Enqueue(Environment.CurrentManagedThreadId);
                beforeRead?.Invoke();
                return base.Read(buffer, offset, count);
            }
        }
    }
}
