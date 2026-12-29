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
using NINA.Astrometry;
using NINA.Core.Interfaces;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.Image.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.ViewModel.Imaging;
using NINA.WPF.Base.Interfaces.Mediator;
using System.Windows;
using System.Windows.Media;

namespace NINA.Test.ViewModel {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class AnchorablePlateSolverVMTest {
        private PlateSolveSettings plateSolveSettings = null!;
        private TelescopeSettings telescopeSettings = null!;
        private Mock<IProfileService> profileService = null!;
        private Mock<ITelescopeMediator> telescopeMediator = null!;
        private Mock<IImagingMediator> imagingMediator = null!;
        private Mock<IMyMessageBoxVM> messageBox = null!;
        private List<string> calls = null!;
        private AnchorablePlateSolverVM sut = null!;

        [SetUp]
        public void Setup() {
            Application app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            if (!app.Resources.Contains("PlatesolveSVG")) {
                app.Resources["PlatesolveSVG"] = new GeometryGroup();
            }

            calls = new List<string>();
            plateSolveSettings = new PlateSolveSettings { Sync = true };
            telescopeSettings = new TelescopeSettings { NoSync = false };
            profileService = new Mock<IProfileService>();
            profileService.SetupGet(x => x.ActiveProfile.PlateSolveSettings).Returns(() => plateSolveSettings);
            profileService.SetupGet(x => x.ActiveProfile.TelescopeSettings).Returns(() => telescopeSettings);
            profileService.SetupGet(x => x.ActiveProfile.CameraSettings).Returns(new CameraSettings());

            telescopeMediator = new Mock<ITelescopeMediator>();
            telescopeMediator
                .Setup(x => x.SetTrackingEnabled(true))
                .Callback(() => calls.Add("track"))
                .Returns(true);
            telescopeMediator
                .Setup(x => x.GetCurrentPosition())
                .Callback(() => calls.Add("position"))
                .Returns(new Coordinates(Angle.ByHours(5), Angle.ByDegree(20), Epoch.J2000));

            // Cancelling at the exposure ends the workflow at the point where it would start to use the camera
            imagingMediator = new Mock<IImagingMediator>();
            imagingMediator
                .Setup(x => x.CaptureAndPrepareImage(It.IsAny<CaptureSequence>(), It.IsAny<PrepareImageParameters>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ApplicationStatus>>()))
                .Callback(() => calls.Add("expose"))
                .ThrowsAsync(new OperationCanceledException());

            messageBox = new Mock<IMyMessageBoxVM>();

            sut = new AnchorablePlateSolverVM(
                profileService.Object,
                Mock.Of<ICameraMediator>(x => x.IsFreeToCapture(It.IsAny<object>()) == true),
                telescopeMediator.Object,
                Mock.Of<IDomeMediator>(),
                Mock.Of<IDomeFollower>(),
                imagingMediator.Object,
                Mock.Of<IApplicationStatusMediator>(),
                Mock.Of<IFilterWheelMediator>(),
                messageBox.Object);
            sut.UpdateDeviceInfo(new CameraInfo { Connected = true });
            SetMount(tracking: false);
        }

        [TearDown]
        public void TearDown() {
            sut?.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Solve_NotTracking_ConfirmedPrompt_StartsTrackingBeforeReadingPositionAndExposing(bool reslew) {
            sut.SlewToTarget = reslew;
            AnswerPrompt(MessageBoxResult.Yes);

            await sut.SolveCommand.ExecuteAsync(null);

            calls.Should().Equal("prompt", "track", "position", "expose");
        }

        [Test]
        public async Task Solve_NotTracking_DeclinedPrompt_DoesNotTouchMountOrCamera() {
            AnswerPrompt(MessageBoxResult.No);

            await sut.SolveCommand.ExecuteAsync(null);

            calls.Should().Equal("prompt");
        }

        [Test]
        public async Task Solve_NotTracking_AutomaticOption_StartsTrackingWithoutPrompt() {
            sut.StartTrackingBeforeSync = true;

            await sut.SolveCommand.ExecuteAsync(null);

            calls.Should().Equal("track", "position", "expose");
        }

        [TestCase(true, true, false, Description = "already tracking")]
        [TestCase(false, false, false, Description = "solve only")]
        [TestCase(false, true, true, Description = "sync disabled for the mount")]
        public async Task Solve_WhenTrackingIsNotRequired_LeavesTrackingUntouched(bool tracking, bool sync, bool noSync) {
            sut.StartTrackingBeforeSync = true;
            sut.Sync = sync;
            telescopeSettings.NoSync = noSync;
            SetMount(tracking);

            await sut.SolveCommand.ExecuteAsync(null);

            calls.Should().Equal("position", "expose");
        }

        [TestCase(true, true, Description = "parked")]
        [TestCase(false, false, Description = "driver cannot set tracking")]
        public async Task Solve_WhenTrackingCannotBeStarted_StopsBeforeExposure(bool parked, bool canSetTracking) {
            sut.StartTrackingBeforeSync = true;
            SetMount(tracking: false, parked, canSetTracking);

            await sut.SolveCommand.ExecuteAsync(null);

            calls.Should().BeEmpty();
        }

        [Test]
        public async Task Solve_MountReportsTrackingLate_RetriesAndContinues() {
            sut.StartTrackingBeforeSync = true;
            var reported = new Queue<bool>(new[] { false, true });
            telescopeMediator
                .Setup(x => x.SetTrackingEnabled(true))
                .Callback(() => calls.Add("track"))
                .Returns(reported.Dequeue);

            await sut.SolveCommand.ExecuteAsync(null);

            calls.Should().Equal("track", "track", "position", "expose");
        }

        [Test]
        public async Task Solve_MountNeverStartsTracking_StopsBeforeExposure() {
            sut.StartTrackingBeforeSync = true;
            telescopeMediator
                .Setup(x => x.SetTrackingEnabled(true))
                .Callback(() => calls.Add("track"))
                .Returns(false);

            await sut.SolveCommand.ExecuteAsync(null);

            calls.Should().Equal("track", "track", "track");
        }

        [TestCase(true, Description = "sync requested")]
        [TestCase(false, Description = "solve only")]
        public async Task Solve_NoMountConnected_NeverPromptsOrStartsTracking(bool sync) {
            sut.Sync = sync;
            sut.UpdateDeviceInfo(new TelescopeInfo { Connected = false });
            AnswerPrompt(MessageBoxResult.Yes);

            await sut.SolveCommand.ExecuteAsync(null);

            calls.Should().NotContain("prompt").And.NotContain("track");
            calls.Contains("expose").Should().Be(!sync);
        }

        [Test]
        public void StartTrackingBeforeSync_IsStoredInProfileAndRefreshedOnProfileChange() {
            sut.StartTrackingBeforeSync.Should().BeFalse();
            sut.StartTrackingBeforeSync = true;
            plateSolveSettings.StartTrackingBeforeSync.Should().BeTrue();

            plateSolveSettings = new PlateSolveSettings();
            var changed = new List<string?>();
            sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
            profileService.Raise(x => x.ProfileChanged += null, EventArgs.Empty);

            changed.Should().Contain(nameof(sut.StartTrackingBeforeSync));
            sut.StartTrackingBeforeSync.Should().BeFalse();
        }

        private void AnswerPrompt(MessageBoxResult answer) {
            messageBox
                .Setup(x => x.Show(It.IsAny<string>(), It.IsAny<string>(), MessageBoxButton.YesNo, MessageBoxResult.No))
                .Callback(() => calls.Add("prompt"))
                .Returns(answer);
        }

        private void SetMount(bool tracking, bool parked = false, bool canSetTracking = true) {
            sut.UpdateDeviceInfo(new TelescopeInfo {
                Connected = true,
                TrackingEnabled = tracking,
                AtPark = parked,
                CanSetTrackingEnabled = canSetTracking
            });
        }
    }
}
