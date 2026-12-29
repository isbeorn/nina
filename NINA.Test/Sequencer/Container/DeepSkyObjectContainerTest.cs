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
using NINA.Astrometry.Interfaces;
using NINA.Astrometry.RiseAndSet;
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyFilterWheel;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.Profile.Interfaces;
using NINA.Sequencer;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.DragDrop;
using NINA.Sequencer.Interfaces;
using NINA.Sequencer.Logic;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.SequenceItem.Telescope;
using NINA.Sequencer.SequenceItem.Utility;
using NINA.Sequencer.Trigger;
using NINA.Sequencer.Utility;
using NINA.Sequencer.Validations;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NUnit.Framework;
using OxyPlot;
using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace NINA.Test.Sequencer.Container {

    [TestFixture]
    public class DeepSkyObjectContainerTest {
        private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

        private NINA.Profile.Profile profile;
        private Mock<IProfileService> profileServiceMock;
        private Mock<INighttimeCalculator> nighttimeCalculatorMock;
        private Mock<IFramingAssistantVM> framingAssistantMock;
        private Mock<IApplicationMediator> applicationMediatorMock;
        private Mock<IPlanetariumFactory> planetariumFactoryMock;
        private Mock<IPlanetarium> planetariumMock;
        private Mock<ICameraMediator> cameraMediatorMock;
        private Mock<IFilterWheelMediator> filterWheelMediatorMock;
        private Mock<ISymbolBroker> symbolBrokerMock;
        private Mock<ISymbolProvider> symbolProviderMock;

        [SetUp]
        public void SetUp() {
            profile = new NINA.Profile.Profile();
            profile.AstrometrySettings.Latitude = 47;
            profile.AstrometrySettings.Longitude = 11;

            profileServiceMock = new Mock<IProfileService>();
            profileServiceMock.SetupGet(x => x.ActiveProfile).Returns(profile);

            nighttimeCalculatorMock = new Mock<INighttimeCalculator>();
            nighttimeCalculatorMock.Setup(x => x.Calculate(It.IsAny<DateTime?>())).Returns(CreateNighttimeData());

            framingAssistantMock = new Mock<IFramingAssistantVM>();
            framingAssistantMock.Setup(x => x.SetCoordinates(It.IsAny<DeepSkyObject>())).ReturnsAsync(true);

            applicationMediatorMock = new Mock<IApplicationMediator>();

            planetariumMock = new Mock<IPlanetarium>();
            planetariumMock.SetupGet(x => x.Name).Returns("TestPlanetarium");
            planetariumFactoryMock = new Mock<IPlanetariumFactory>();
            planetariumFactoryMock.Setup(x => x.GetPlanetarium()).Returns(planetariumMock.Object);

            cameraMediatorMock = new Mock<ICameraMediator>();
            cameraMediatorMock.Setup(x => x.GetInfo()).Returns(new CameraInfo {
                Connected = true,
                CanSetGain = true,
                CanSetOffset = true,
                DefaultGain = 11,
                DefaultOffset = 22
            });

            filterWheelMediatorMock = new Mock<IFilterWheelMediator>();
            filterWheelMediatorMock.Setup(x => x.GetInfo()).Returns(new FilterWheelInfo {
                Connected = true,
                SelectedFilter = new FilterInfo { Name = "L", Position = 1 }
            });

            symbolProviderMock = new Mock<ISymbolProvider>();
            symbolBrokerMock = new Mock<ISymbolBroker>();
            symbolBrokerMock.As<ISymbolBrokerProviderApi>()
                .Setup(x => x.GetInternalProvider("NINA"))
                .Returns(symbolProviderMock.Object);
        }

        [TearDown]
        public void TearDown() {
            profile?.Dispose();
        }

        /// <summary>
        /// Verifies the Constructor Initializes Target Commands And Exposure State scenario for the sequencer behavior under test.
        /// </summary>
        [Test]
        public void Constructor_InitializesTargetCommandsAndExposureState() {
            DeepSkyObjectContainer sut = CreateSut();

            sut.Target.Should().NotBeNull();
            sut.Target.InputCoordinates.Should().NotBeNull();
            sut.ExposureInfoList.Should().BeEmpty();
            sut.ExposureInfoSummary.Should().BeEmpty();
            sut.CoordsToFramingCommand.Should().NotBeNull();
            sut.CoordsFromPlanetariumCommand.Should().NotBeNull();
            sut.DropTargetCommand.Should().NotBeNull();
            sut.DeleteExposureInfoCommand.Should().NotBeNull();
        }

        /// <summary>
        /// Verifies an inherited slew instruction remains attached to its target context and updates when that target's coordinates change.
        /// </summary>
        [Test]
        public void TargetCoordinatesChanged_UpdatesInheritedSlewScopeCoordinates() {
            DeepSkyObjectContainer sut = CreateSut();
            Coordinates initialCoordinates = new Coordinates(Angle.ByDegree(10), Angle.ByDegree(20), Epoch.J2000);
            Coordinates updatedCoordinates = new Coordinates(Angle.ByDegree(30), Angle.ByDegree(40), Epoch.J2000);
            Mock<ITelescopeMediator> telescopeMediatorMock = new Mock<ITelescopeMediator>();
            telescopeMediatorMock.Setup(x => x.GetInfo()).Returns(new TelescopeInfo { Connected = true });
            SlewScopeToRaDec slew = new SlewScopeToRaDec(telescopeMediatorMock.Object, new Mock<IGuiderMediator>().Object);

            sut.Target.InputCoordinates.Coordinates = initialCoordinates;
            sut.Add(slew);

            slew.Inherited.Should().BeTrue();
            slew.Coordinates.Coordinates.RADegrees.Should().BeApproximately(10, 1e-10);
            slew.Coordinates.Coordinates.Dec.Should().BeApproximately(20, 1e-10);

            sut.Target.InputCoordinates.Coordinates = updatedCoordinates;

            slew.Inherited.Should().BeTrue();
            slew.Coordinates.Coordinates.RADegrees.Should().BeApproximately(30, 1e-10);
            slew.Coordinates.Coordinates.Dec.Should().BeApproximately(40, 1e-10);
            slew.Coordinates.Coordinates.Should().NotBeSameAs(updatedCoordinates);
        }

        /// <summary>
        /// Verifies moving an inherited slew instruction from one target container to another refreshes it to the new target and stops following the old one.
        /// </summary>
        [Test]
        public void AddToDifferentTarget_UpdatesInheritedSlewScopeCoordinatesToNewTarget() {
            DeepSkyObjectContainer firstTarget = CreateSut();
            DeepSkyObjectContainer secondTarget = CreateSut();
            Coordinates firstCoordinates = new Coordinates(Angle.ByDegree(10), Angle.ByDegree(20), Epoch.J2000);
            Coordinates firstUpdatedCoordinates = new Coordinates(Angle.ByDegree(30), Angle.ByDegree(40), Epoch.J2000);
            Coordinates secondCoordinates = new Coordinates(Angle.ByDegree(50), Angle.ByDegree(60), Epoch.J2000);
            Coordinates secondUpdatedCoordinates = new Coordinates(Angle.ByDegree(70), Angle.ByDegree(80), Epoch.J2000);
            Mock<ITelescopeMediator> telescopeMediatorMock = new Mock<ITelescopeMediator>();
            telescopeMediatorMock.Setup(x => x.GetInfo()).Returns(new TelescopeInfo { Connected = true });
            SlewScopeToRaDec slew = new SlewScopeToRaDec(telescopeMediatorMock.Object, new Mock<IGuiderMediator>().Object);

            firstTarget.Target.InputCoordinates.Coordinates = firstCoordinates;
            secondTarget.Target.InputCoordinates.Coordinates = secondCoordinates;
            firstTarget.Add(slew);

            slew.Inherited.Should().BeTrue();
            slew.Coordinates.Coordinates.RADegrees.Should().BeApproximately(10, 1e-10);
            slew.Coordinates.Coordinates.Dec.Should().BeApproximately(20, 1e-10);

            secondTarget.Add(slew);

            firstTarget.Items.Should().NotContain(slew);
            secondTarget.Items.Should().Contain(slew);
            slew.Parent.Should().BeSameAs(secondTarget);
            slew.Inherited.Should().BeTrue();
            slew.Coordinates.Coordinates.RADegrees.Should().BeApproximately(50, 1e-10);
            slew.Coordinates.Coordinates.Dec.Should().BeApproximately(60, 1e-10);
            slew.Coordinates.Coordinates.Should().NotBeSameAs(secondCoordinates);

            firstTarget.Target.InputCoordinates.Coordinates = firstUpdatedCoordinates;

            slew.Coordinates.Coordinates.RADegrees.Should().BeApproximately(50, 1e-10);
            slew.Coordinates.Coordinates.Dec.Should().BeApproximately(60, 1e-10);

            secondTarget.Target.InputCoordinates.Coordinates = secondUpdatedCoordinates;

            slew.Coordinates.Coordinates.RADegrees.Should().BeApproximately(70, 1e-10);
            slew.Coordinates.Coordinates.Dec.Should().BeApproximately(80, 1e-10);
            slew.Coordinates.Coordinates.Should().NotBeSameAs(secondUpdatedCoordinates);
        }

        /// <summary>
        /// Verifies the Exposure Info Uses Current Filter Camera Defaults And Reuses Matching Entry scenario for the sequencer behavior under test.
        /// </summary>
        [Test]
        public void ExposureInfo_UsesCurrentFilterCameraDefaultsAndReusesMatchingEntry() {
            DeepSkyObjectContainer sut = CreateSut();
            Mock<IExposureItem> exposure = CreateExposureItem(CaptureSequence.ImageTypes.LIGHT);

            ExposureInfo first = sut.GetOrCreateExposureCountForItemAndCurrentFilter(exposure.Object, roi: 0);
            ExposureInfo second = sut.GetOrCreateExposureCountForItemAndCurrentFilter(exposure.Object, roi: 0);

            second.Should().BeSameAs(first);
            first.Filter.Should().Be("L");
            first.ExposureTime.Should().Be(60);
            first.Gain.Should().Be(11);
            first.Offset.Should().Be(22);
            first.BinningX.Should().Be(1);
            first.BinningY.Should().Be(1);
            first.ROI.Should().Be(0);

            sut.IncrementExposureCountForItemAndCurrentFilter(exposure.Object, roi: 0);

            first.Count.Should().Be(1);
            sut.ExposureInfoSummary.Should().Be("L - 0:01:00");

            sut.DeleteExposureInfoCommand.Execute(first);

            sut.ExposureInfoList.Should().BeEmpty();
            sut.ExposureInfoSummary.Should().BeEmpty();
        }

        [Test]
        public void ExposureInfo_SummaryReadInLayoutWhileNewEntryWaitsForUiThread_DoesNotDeadlock() {
            DeepSkyObjectContainer sut = CreateSut();
            Mock<IExposureItem> exposure = CreateExposureItem(CaptureSequence.ImageTypes.LIGHT);
            using var ui = new UiThread();
            sut.ExposureInfoList = ui.CreateCollection();
            var layoutStarted = new ManualResetEventSlim();
            var addPosted = new ManualResetEventSlim();

            // A lock wait on the UI thread does not run the pending collection change
            Task<string> summary = ui.ReadInLayout(() => {
                layoutStarted.Set();
                addPosted.Wait(TestTimeout);
                return sut.ExposureInfoSummary;
            });
            layoutStarted.Wait(TestTimeout).Should().BeTrue();
            ui.Dispatcher.Hooks.OperationPosted += (_, _) => addPosted.Set();
            Task<ExposureInfo> entry = StartExposure(sut, exposure);

            summary.Wait(TestTimeout).Should().BeTrue("the UI thread must not wait for the exposure that waits for the UI thread");
            addPosted.IsSet.Should().BeTrue();
            entry.Wait(TestTimeout).Should().BeTrue();
            summary.Result.Should().BeEmpty();
            sut.ExposureInfoList.Should().ContainSingle().Which.Should().BeSameAs(entry.Result);
            sut.ExposureInfoSummary.Should().Be("L - 0:00:00");
        }

        [Test]
        public void ExposureInfo_EntryDeletedWhileNewEntryWaitsForUiThread_StillAddsNewEntry() {
            DeepSkyObjectContainer sut = CreateSut();
            Mock<IExposureItem> exposure = CreateExposureItem(CaptureSequence.ImageTypes.LIGHT);
            using var ui = new UiThread();
            sut.ExposureInfoList = ui.CreateCollection();
            ExposureInfo kept = CreateExposureInfo("Ha", 0);
            ExposureInfo deleted = CreateExposureInfo("OIII", 0);
            sut.ExposureInfoList.Add(kept);
            sut.ExposureInfoList.Add(deleted);
            var unhandled = new List<Exception>();
            ui.Dispatcher.UnhandledException += (_, e) => {
                unhandled.Add(e.Exception);
                e.Handled = true;
            };
            var deleteStarted = new ManualResetEventSlim();
            var addPosted = new ManualResetEventSlim();

            // The new entry takes its index while the list still has both entries and is inserted after the delete
            Task delete = ui.Dispatcher.InvokeAsync(() => {
                deleteStarted.Set();
                addPosted.Wait(TestTimeout);
                sut.DeleteExposureInfoCommand.Execute(deleted);
            }).Task;
            deleteStarted.Wait(TestTimeout).Should().BeTrue();
            ui.Dispatcher.Hooks.OperationPosted += (_, _) => addPosted.Set();
            Task<ExposureInfo> entry = StartExposure(sut, exposure);

            Task.WaitAll([delete, entry], TestTimeout).Should().BeTrue();
            addPosted.IsSet.Should().BeTrue();
            unhandled.Should().BeEmpty();
            sut.ExposureInfoList.Should().Equal(kept, entry.Result);
            sut.ExposureInfoSummary.Should().Be("Ha - 0:01:00 | L - 0:00:00");
        }

        [Test]
        public void ExposureInfo_ExposuresStartTogether_ShareOneEntry() {
            DeepSkyObjectContainer sut = CreateSut();
            Mock<IExposureItem> exposure = CreateExposureItem(CaptureSequence.ImageTypes.LIGHT);
            using var ui = new UiThread();
            sut.ExposureInfoList = ui.CreateCollection();
            var uiBusy = new ManualResetEventSlim();
            var release = new ManualResetEventSlim();
            var addPosted = new ManualResetEventSlim();
            _ = ui.Dispatcher.BeginInvoke(() => {
                uiBusy.Set();
                release.Wait(TestTimeout);
            });
            uiBusy.Wait(TestTimeout).Should().BeTrue();
            ui.Dispatcher.Hooks.OperationPosted += (_, _) => addPosted.Set();

            Task<ExposureInfo> first = StartExposure(sut, exposure);
            addPosted.Wait(TestTimeout).Should().BeTrue();
            Task<ExposureInfo> second = StartExposure(sut, exposure);
            // Gives the second exposure the chance to search while the entry of the first one is not in the list yet
            second.Wait(TimeSpan.FromMilliseconds(200));
            release.Set();

            Task.WaitAll([first, second], TestTimeout).Should().BeTrue();
            second.Result.Should().BeSameAs(first.Result);
            sut.ExposureInfoList.Should().ContainSingle().Which.Should().BeSameAs(first.Result);
        }

        [Test]
        public void ExposureInfoSummary_ReadWhileUiThreadChangesList_StaysConsistent() {
            DeepSkyObjectContainer sut = CreateSut();
            using var ui = new UiThread();
            sut.ExposureInfoList = ui.CreateCollection();
            ui.Dispatcher.Invoke(() => {
                for (int gain = 0; gain < 50; gain++) {
                    sut.ExposureInfoList.Add(CreateExposureInfo("L", gain));
                }
            });

            Task changes = ui.Dispatcher.InvokeAsync(() => {
                for (int i = 0; i < 5000; i++) {
                    sut.ExposureInfoList.Add(CreateExposureInfo("Ha", i));
                    sut.ExposureInfoList.RemoveAt(50);
                }
            }).Task;
            var summaries = new HashSet<string>();
            while (!changes.IsCompleted) {
                summaries.Add(sut.ExposureInfoSummary);
            }

            changes.Wait(TestTimeout).Should().BeTrue();
            summaries.Should().BeSubsetOf(["L - 0:50:00", "L - 0:50:00 | Ha - 0:01:00"]);
            sut.ExposureInfoSummary.Should().Be("L - 0:50:00");
        }

        [Test]
        public void ExposureInfoSummary_FollowsEveryWayToChangeTheList() {
            DeepSkyObjectContainer sut = CreateSut();
            AsyncObservableCollection<ExposureInfo> replaced = sut.ExposureInfoList;
            var changes = new List<string?>();
            sut.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

            sut.ExposureInfoList = new AsyncObservableCollection<ExposureInfo>([CreateExposureInfo("L", 0)]);

            changes.Should().Equal(nameof(sut.ExposureInfoList), nameof(sut.ExposureInfoSummary));
            sut.ExposureInfoSummary.Should().Be("L - 0:01:00");
            replaced.Add(CreateExposureInfo("Ha", 0));
            sut.ExposureInfoSummary.Should().Be("L - 0:01:00", "a replaced list no longer belongs to the target");

            Newtonsoft.Json.JsonConvert.PopulateObject(
                """{"ExposureInfoList":[{"Count":3,"Filter":"OIII","ExposureTime":60.0,"Gain":1,"Offset":1,"ImageType":"LIGHT","BinningX":1,"BinningY":1,"ROI":1.0}]}""", sut);
            sut.ExposureInfoSummary.Should().Be("L - 0:01:00 | OIII - 0:03:00");

            sut.ExposureInfoList.Clear();
            sut.ExposureInfoSummary.Should().BeEmpty();
        }

        /// <summary>
        /// Verifies the Exposure Info Ignores Non Light Exposure Items scenario for the sequencer behavior under test.
        /// </summary>
        [Test]
        public void ExposureInfo_IgnoresNonLightExposureItems() {
            DeepSkyObjectContainer sut = CreateSut();
            Mock<IExposureItem> darkExposure = CreateExposureItem(CaptureSequence.ImageTypes.DARK);

            ExposureInfo result = sut.GetOrCreateExposureCountForItemAndCurrentFilter(darkExposure.Object, roi: 1);

            result.Should().BeNull();
            sut.ExposureInfoList.Should().BeEmpty();
        }

        [Test]
        public void Clone_PreservesFailureSettingsOnEachInstructionSet() {
            var target = CreateSut();
            target.Attempts = 4;
            target.ErrorBehavior = InstructionErrorBehavior.AbortOnError;
            target.Add(new SequentialContainer());
            target.Add(new ParallelContainer());
            target.Add(new LinkedTemplateContainer(new TemplateLinkResolver()));

            foreach (var child in target.Items) {
                child.Attempts = 2;
                child.ErrorBehavior = InstructionErrorBehavior.SkipInstructionSetOnError;
            }

            var clone = (DeepSkyObjectContainer)target.Clone();

            clone.Attempts.Should().Be(4);
            clone.ErrorBehavior.Should().Be(InstructionErrorBehavior.AbortOnError);
            clone.Items.Should().HaveCount(3).And.OnlyContain(child =>
                child.Attempts == 2 && child.ErrorBehavior == InstructionErrorBehavior.SkipInstructionSetOnError);
        }

        /// <summary>
        /// Verifies the Clone Copies Target Exposure Info And Reparents Children scenario for the sequencer behavior under test.
        /// </summary>
        [Test]
        public void Clone_CopiesTargetExposureInfoAndReparentsChildren() {
            DeepSkyObjectContainer sut = CreateSut();
            sut.Name = "M31";
            sut.Target.TargetName = "M31";
            sut.Target.InputCoordinates.Coordinates = new Coordinates(Angle.ByHours(1.5), Angle.ByDegree(42), Epoch.J2000);
            sut.Target.PositionAngle = 33;
            sut.ExposureInfoListExpanded = true;
            sut.ExposureInfoList.Add(new ExposureInfo("L", 30, 11, 22, CaptureSequence.ImageTypes.LIGHT, 1, 1, 0));

            Annotation child = new Annotation();
            LoopCondition condition = new LoopCondition();
            Mock<ISequenceTrigger> trigger = new Mock<ISequenceTrigger>();
            Mock<ISequenceTrigger> triggerClone = new Mock<ISequenceTrigger>();
            trigger.Setup(x => x.Clone()).Returns(triggerClone.Object);
            sut.Add(child);
            sut.Add(condition);
            sut.Add(trigger.Object);

            DeepSkyObjectContainer clone = (DeepSkyObjectContainer)sut.Clone();

            clone.Should().NotBeSameAs(sut);
            clone.Name.Should().Be(sut.Name);
            clone.Target.Should().NotBeSameAs(sut.Target);
            clone.Target.TargetName.Should().Be("M31");
            clone.Target.PositionAngle.Should().Be(33);
            clone.Target.InputCoordinates.Coordinates.RA.Should().Be(sut.Target.InputCoordinates.Coordinates.RA);
            clone.Target.InputCoordinates.Coordinates.Dec.Should().Be(sut.Target.InputCoordinates.Coordinates.Dec);
            clone.ExposureInfoListExpanded.Should().BeTrue();
            clone.ExposureInfoList.Should().HaveCount(1);
            clone.Items.Should().HaveCount(1);
            clone.Items[0].Parent.Should().BeSameAs(clone);
            clone.Conditions.Should().HaveCount(1);
            clone.Conditions[0].Parent.Should().BeSameAs(clone);
            clone.Triggers.Should().ContainSingle().Which.Should().BeSameAs(triggerClone.Object);
            triggerClone.Verify(x => x.AttachNewParent(clone), Times.Once);
        }

        [Test]
        public void Clone_NotifiesChildrenOnlyWhenTheyAreAttached() {
            DeepSkyObjectContainer sut = CreateSut();
            sut.Target.TargetName = "M31";
            sut.Target.InputCoordinates.Coordinates = new Coordinates(Angle.ByHours(1.5), Angle.ByDegree(42), Epoch.J2000);
            sut.Target.PositionAngle = 33;
            Mock<ISequenceItem> child = new Mock<ISequenceItem>();
            Mock<ISequenceItem> childClone = new Mock<ISequenceItem>();
            Mock<IValidatable> childCloneValidation = childClone.As<IValidatable>();
            child.Setup(x => x.Clone()).Returns(childClone.Object);
            sut.Add(child.Object);

            DeepSkyObjectContainer clone = (DeepSkyObjectContainer)sut.Clone();

            childClone.Verify(x => x.AfterParentChanged(), Times.Never);
            childCloneValidation.Verify(x => x.Validate(), Times.Never);
            childClone.Verify(x => x.AttachNewParent(clone), Times.Once);

            clone.Target.PositionAngle = 34;
            childClone.Verify(x => x.AfterParentChanged(), Times.Once);
        }

        /// <summary>
        /// Verifies the Execute Adds Target Symbols And Uninitializes Them After Execution scenario for the sequencer behavior under test.
        /// </summary>
        [Test]
        public async Task Execute_AddsTargetSymbolsAndUninitializesThemAfterExecution() {
            DeepSkyObjectContainer sut = CreateSut();
            sut.Target.TargetName = "M31";
            sut.Target.InputCoordinates.Coordinates = new Coordinates(Angle.ByHours(1.5), Angle.ByDegree(42), Epoch.J2000);
            sut.Target.PositionAngle = 33;

            await sut.Execute(default, CancellationToken.None);

            symbolBrokerMock.As<ISymbolBrokerProviderApi>().Verify(x => x.AddOrUpdateSymbol(symbolProviderMock.Object, "TargetName", "M31"), Times.Once);
            symbolBrokerMock.As<ISymbolBrokerProviderApi>().Verify(x => x.AddOrUpdateSymbol(symbolProviderMock.Object, "TargetRAJ2000", It.Is<object>(value => value != null && value.GetType() == typeof(double) && Math.Abs((double)value - 1.5) < 0.0001)), Times.Once);
            symbolBrokerMock.As<ISymbolBrokerProviderApi>().Verify(x => x.AddOrUpdateSymbol(symbolProviderMock.Object, "TargetDecJ2000", It.Is<object>(value => value != null && value.GetType() == typeof(double) && Math.Abs((double)value - 42) < 0.0001)), Times.Once);
            symbolBrokerMock.As<ISymbolBrokerProviderApi>().Verify(x => x.AddOrUpdateSymbol(symbolProviderMock.Object, "TargetPositionAngle", 33d), Times.Once);
            symbolBrokerMock.As<ISymbolBrokerProviderApi>().Verify(x => x.AddOrUpdateSymbol(symbolProviderMock.Object, "TargetName", null), Times.Once);
            symbolBrokerMock.As<ISymbolBrokerProviderApi>().Verify(x => x.AddOrUpdateSymbol(symbolProviderMock.Object, "TargetRAJ2000", null), Times.Once);
            symbolBrokerMock.As<ISymbolBrokerProviderApi>().Verify(x => x.AddOrUpdateSymbol(symbolProviderMock.Object, "TargetDecJ2000", null), Times.Once);
            symbolBrokerMock.As<ISymbolBrokerProviderApi>().Verify(x => x.AddOrUpdateSymbol(symbolProviderMock.Object, "TargetPositionAngle", null), Times.Once);
            symbolBrokerMock.As<ISymbolBrokerProviderApi>().Verify(x => x.RemoveSymbol(symbolProviderMock.Object, It.IsAny<string>()), Times.Never);
        }

        /// <summary>
        /// Verifies the Coords To Framing Sends Current Target And Switches To Framing Tab scenario for the sequencer behavior under test.
        /// </summary>
        [Test]
        public async Task CoordsToFraming_SendsCurrentTargetAndSwitchesToFramingTab() {
            DeepSkyObjectContainer sut = CreateSut();
            sut.Target.TargetName = "M31";
            sut.Target.InputCoordinates.Coordinates = new Coordinates(Angle.ByHours(1.5), Angle.ByDegree(42), Epoch.J2000);
            sut.Target.PositionAngle = 33;

            bool result = await InvokePrivateTask<bool>(sut, "CoordsToFraming");

            result.Should().BeTrue();
            applicationMediatorMock.Verify(x => x.ChangeTab(ApplicationTab.FRAMINGASSISTANT), Times.Once);
            framingAssistantMock.Verify(x => x.SetCoordinates(It.Is<DeepSkyObject>(d =>
                d.Name == "M31"
                && d.RotationPositionAngle == 33)), Times.Once);
        }

        /// <summary>
        /// Verifies the framing command wrapper starts the asynchronous coordinate transfer used by the UI command.
        /// </summary>
        [Test]
        public async Task CoordsToFramingCommand_InvokesAsyncFramingTransfer() {
            DeepSkyObjectContainer sut = CreateSut();
            sut.Target.TargetName = "M31";
            sut.Target.InputCoordinates.Coordinates = new Coordinates(Angle.ByHours(1.5), Angle.ByDegree(42), Epoch.J2000);
            TaskCompletionSource<DeepSkyObject> sentTarget = new TaskCompletionSource<DeepSkyObject>();
            framingAssistantMock
                .Setup(x => x.SetCoordinates(It.IsAny<DeepSkyObject>()))
                .Callback<DeepSkyObject>(dso => sentTarget.TrySetResult(dso))
                .ReturnsAsync(true);

            sut.CoordsToFramingCommand.Execute(null);

            DeepSkyObject result = await sentTarget.Task.WaitAsync(TimeSpan.FromSeconds(1));
            result.Name.Should().Be("M31");
            applicationMediatorMock.Verify(x => x.ChangeTab(ApplicationTab.FRAMINGASSISTANT), Times.Once);
        }

        /// <summary>
        /// Verifies the Coords From Planetarium Updates Target And Uses Rotation When Available scenario for the sequencer behavior under test.
        /// </summary>
        [Test]
        public async Task CoordsFromPlanetarium_UpdatesTargetAndUsesRotationWhenAvailable() {
            DeepSkyObjectContainer sut = CreateSut();
            DeepSkyObject planetariumTarget = new DeepSkyObject(
                "M42",
                new Coordinates(Angle.ByHours(5.5), Angle.ByDegree(-5), Epoch.J2000),
                profile.AstrometrySettings.Horizon);
            planetariumMock.Setup(x => x.GetTarget()).ReturnsAsync(planetariumTarget);
            planetariumMock.SetupGet(x => x.CanGetRotationAngle).Returns(true);
            planetariumMock.Setup(x => x.GetRotationAngle()).ReturnsAsync(123);

            bool result = await InvokePrivateTask<bool>(sut, "CoordsFromPlanetarium");

            result.Should().BeTrue();
            sut.Name.Should().Be("M42");
            sut.Target.TargetName.Should().Be("M42");
            sut.Target.PositionAngle.Should().Be(123);
            sut.Target.InputCoordinates.Coordinates.RA.Should().Be(planetariumTarget.Coordinates.RA);
        }

        /// <summary>
        /// Verifies the planetarium command wrapper starts the asynchronous target import used by the UI command.
        /// </summary>
        [Test]
        public void CoordsFromPlanetariumCommand_InvokesAsyncPlanetariumImport() {
            DeepSkyObjectContainer sut = CreateSut();
            DeepSkyObject planetariumTarget = new DeepSkyObject(
                "M45",
                new Coordinates(Angle.ByHours(3.8), Angle.ByDegree(24), Epoch.J2000),
                profile.AstrometrySettings.Horizon);
            planetariumMock.Setup(x => x.GetTarget()).ReturnsAsync(planetariumTarget);

            sut.CoordsFromPlanetariumCommand.Execute(null);

            SpinWait.SpinUntil(() => sut.Target.TargetName == "M45", TimeSpan.FromSeconds(1)).Should().BeTrue();
            sut.Name.Should().Be("M45");
            sut.Target.InputCoordinates.Coordinates.RA.Should().Be(planetariumTarget.Coordinates.RA);
        }

        /// <summary>
        /// Verifies dropping a saved target into the container copies target metadata and exposure accounting from the source target container.
        /// </summary>
        [Test]
        public void DropTargetCommand_CopiesTargetAndExposureInfoFromTargetSequenceContainer() {
            DeepSkyObjectContainer sut = CreateSut();
            DeepSkyObjectContainer source = CreateSut();
            source.Target.TargetName = "M33";
            source.Target.InputCoordinates.Coordinates = new Coordinates(Angle.ByHours(1.2), Angle.ByDegree(30), Epoch.J2000);
            source.Target.PositionAngle = 15;
            source.ExposureInfoList.Add(new ExposureInfo("Ha", 300, 100, 50, CaptureSequence.ImageTypes.LIGHT, 1, 1, 0));
            TargetSequenceContainer targetSequenceContainer = new TargetSequenceContainer(profileServiceMock.Object, source);

            sut.DropTargetCommand.Execute(new DropIntoParameters(targetSequenceContainer));

            sut.Name.Should().Be("M33");
            sut.Target.TargetName.Should().Be("M33");
            sut.Target.PositionAngle.Should().Be(15);
            sut.Target.InputCoordinates.Coordinates.RA.Should().Be(source.Target.InputCoordinates.Coordinates.RA);
            sut.ExposureInfoList.Should().ContainSingle().Which.Filter.Should().Be("Ha");
        }

        /// <summary>
        /// Verifies profile and nighttime events refresh target position, custom horizon, and cached nighttime data.
        /// </summary>
        [Test]
        public void ServiceEvents_UpdateTargetLocationHorizonAndNighttimeData() {
            DeepSkyObjectContainer sut = CreateSut();
            NighttimeData replacementNighttimeData = CreateNighttimeData();
            profile.AstrometrySettings.Latitude = 12;
            profile.AstrometrySettings.Longitude = 34;
            nighttimeCalculatorMock.Setup(x => x.Calculate(It.IsAny<DateTime?>())).Returns(replacementNighttimeData);
            sut.Target.DeepSkyObject = new DeepSkyObject("M31", new Coordinates(Angle.ByHours(1), Angle.ByDegree(1), Epoch.J2000), null);

            profileServiceMock.Raise(x => x.LocationChanged += null, EventArgs.Empty);
            profileServiceMock.Raise(x => x.HorizonChanged += null, EventArgs.Empty);
            nighttimeCalculatorMock.Raise(x => x.OnReferenceDayChanged += null, EventArgs.Empty);

            sut.NighttimeData.Should().BeSameAs(replacementNighttimeData);
            sut.Target.DeepSkyObject.Altitudes.Should().NotBeNull();
        }

        /// <summary>
        /// Verifies a location change always reaches the target, but refreshes the children only inside a sequence.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void LocationChanged_RefreshesChildrenOnlyInsideASequence(bool insideSequence) {
            DeepSkyObjectContainer sut = CreateSut();
            Mock<ISequenceItem> child = new Mock<ISequenceItem>();
            sut.Add(child.Object);
            if (insideSequence) {
                new SequenceRootContainer().Add(sut);
            }
            Mock<IDeepSkyObject> deepSkyObject = new Mock<IDeepSkyObject>();
            sut.Target.DeepSkyObject = deepSkyObject.Object;
            profile.AstrometrySettings.Latitude = 12;
            profile.AstrometrySettings.Longitude = 34;
            child.Invocations.Clear();

            profileServiceMock.Raise(x => x.LocationChanged += null, EventArgs.Empty);

            deepSkyObject.Verify(x => x.SetDateAndPosition(It.IsAny<DateTime>(), 12, 34), Times.Once);
            child.Verify(x => x.AfterParentChanged(), insideSequence ? Times.Once() : Times.Never());

            child.Invocations.Clear();
            sut.Target.TargetName = "Renamed";
            child.Verify(x => x.AfterParentChanged(), Times.Once);
        }

        /// <summary>
        /// Verifies re-entrant coordinate change notifications are ignored after the defensive recursion threshold is reached.
        /// </summary>
        [Test]
        public void TargetCoordinatesChanged_ReentrantDepthLimitReturnsWithoutParentRefresh() {
            DeepSkyObjectContainer sut = CreateSut();
            SetPrivateField(sut, "coordinatesChangedEventDepth", 5);

            Action act = () => InvokePrivate(sut, "Target_OnCoordinatesChanged", sut.Target, EventArgs.Empty);

            act.Should().NotThrow();
            GetPrivateField<int>(sut, "coordinatesChangedEventDepth").Should().Be(5);
        }

        /// <summary>
        /// Verifies exposure accounting substitutes default 1x1 binning when an exposure item has no binning mode assigned.
        /// </summary>
        [Test]
        public void ExposureInfo_UsesDefaultBinningWhenExposureItemHasNoBinning() {
            DeepSkyObjectContainer sut = CreateSut();
            Mock<IExposureItem> exposure = CreateExposureItem(CaptureSequence.ImageTypes.LIGHT);
            exposure.SetupProperty(x => x.Binning, null);

            ExposureInfo result = sut.GetOrCreateExposureCountForItemAndCurrentFilter(exposure.Object, roi: 0.5);

            result.BinningX.Should().Be(1);
            result.BinningY.Should().Be(1);
            result.ROI.Should().Be(0.5);
        }

        /// <summary>
        /// Verifies the string representation includes target name, coordinates, and rotation angle for diagnostics.
        /// </summary>
        [Test]
        public void ToString_IncludesTargetDetails() {
            DeepSkyObjectContainer sut = CreateSut();
            sut.Name = "DSO";
            sut.Target.TargetName = "M31";
            sut.Target.InputCoordinates.Coordinates = new Coordinates(Angle.ByHours(1), Angle.ByDegree(2), Epoch.J2000);
            sut.Target.PositionAngle = 45;

            string result = sut.ToString();

            result.Should().Contain("M31").And.Contain("45");
        }

        /// <summary>
        /// Verifies the Target Sequence Container Exposes Grouping And Collapses Clone When Profile Requests It scenario for the sequencer behavior under test.
        /// </summary>
        [Test]
        public void TargetSequenceContainer_ExposesGroupingAndCollapsesCloneWhenProfileRequestsIt() {
            profile.SequenceSettings.CollapseSequencerTemplatesByDefault = true;
            Mock<IDeepSkyObjectContainer> containerMock = new Mock<IDeepSkyObjectContainer>();
            Mock<IDeepSkyObjectContainer> cloneMock = new Mock<IDeepSkyObjectContainer>();
            cloneMock.SetupProperty(x => x.IsExpanded, true);
            containerMock.SetupGet(x => x.Name).Returns("M31");
            containerMock.Setup(x => x.Clone()).Returns(cloneMock.Object);
            TargetSequenceContainer sut = new TargetSequenceContainer(profileServiceMock.Object, containerMock.Object) {
                SubGroups = new[] { "Galaxy", "Spring" }
            };

            IDeepSkyObjectContainer clone = sut.Clone();

            sut.Name.Should().Be("M31");
            sut.Grouping.Should().Contain("Galaxy").And.Contain("Spring");
            sut.Parent.Should().BeNull();
            clone.Should().BeSameAs(cloneMock.Object);
            clone.IsExpanded.Should().BeFalse();
        }

        private static ExposureInfo CreateExposureInfo(string filter, int gain) {
            return new ExposureInfo(filter, 60, gain, 1, CaptureSequence.ImageTypes.LIGHT, 1, 1, 1) { Count = 1 };
        }

        private static Task<ExposureInfo> StartExposure(DeepSkyObjectContainer container, Mock<IExposureItem> exposure) {
            return Task.Factory.StartNew(
                () => container.GetOrCreateExposureCountForItemAndCurrentFilter(exposure.Object, roi: 1),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        /// <summary>
        /// A separate UI thread. If it blocks for ever, the test fails after its timeout and the test host still ends.
        /// </summary>
        private sealed class UiThread : IDisposable {

            public UiThread() {
                using var started = new ManualResetEventSlim();
                var thread = new Thread(() => {
                    Dispatcher = Dispatcher.CurrentDispatcher;
                    started.Set();
                    Dispatcher.Run();
                }) { IsBackground = true };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                started.Wait();
            }

            public Dispatcher Dispatcher { get; private set; } = null!;

            public AsyncObservableCollection<ExposureInfo> CreateCollection() {
                var collection = new AsyncObservableCollection<ExposureInfo>();
                // The collection always takes the dispatcher of the application, which belongs to another test
                typeof(AsyncObservableCollection<ExposureInfo>)
                    .GetField("_synchronizationContext", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(collection, new DispatcherSynchronizationContext(Dispatcher));
                return collection;
            }

            public Task<string> ReadInLayout(Func<string> read) {
                return Dispatcher.InvokeAsync(() => {
                    var element = new LayoutReader(read);
                    element.Measure(new Size(1, 1));
                    return element.Value;
                }).Task;
            }

            public void Dispose() {
                Dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
            }

            private sealed class LayoutReader(Func<string> read) : FrameworkElement {
                public string Value { get; private set; } = string.Empty;

                protected override Size MeasureOverride(Size availableSize) {
                    Value = read();
                    return default;
                }
            }
        }

        private DeepSkyObjectContainer CreateSut() {
            return new DeepSkyObjectContainer(
                profileServiceMock.Object,
                nighttimeCalculatorMock.Object,
                framingAssistantMock.Object,
                applicationMediatorMock.Object,
                planetariumFactoryMock.Object,
                cameraMediatorMock.Object,
                filterWheelMediatorMock.Object,
                symbolBrokerMock.Object);
        }

        private Mock<IExposureItem> CreateExposureItem(string imageType) {
            Mock<IExposureItem> exposure = new Mock<IExposureItem>();
            exposure.SetupProperty(x => x.ExposureTime, 60);
            exposure.SetupProperty(x => x.Gain, -1);
            exposure.SetupProperty(x => x.Offset, -1);
            exposure.SetupProperty(x => x.ImageType, imageType);
            exposure.SetupProperty(x => x.Binning, new BinningMode(1, 1));
            return exposure;
        }

        private static NighttimeData CreateNighttimeData() {
            DateTime referenceDate = new DateTime(2026, 4, 16, 12, 0, 0);
            RiseAndSetEvent sunRiseAndSet = new CustomRiseAndSet(referenceDate.AddHours(18), referenceDate.AddHours(7));

            return new NighttimeData(
                referenceDate,
                referenceDate,
                AstroUtil.MoonPhase.Unknown,
                null,
                null,
                null,
                sunRiseAndSet,
                null,
                null);
        }

        private static async Task<T> InvokePrivateTask<T>(object target, string methodName) {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new AssertionException("Expected reflected member was not found.");

            Task<T> task = method.Invoke(target, Array.Empty<object>()).Should().BeAssignableTo<Task<T>>().Which;
            return await task;
        }

        private static object? InvokePrivate(object target, string methodName, params object[] args) {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new AssertionException("Expected reflected member was not found.");

            return method.Invoke(target, args);
        }

        private static void SetPrivateField(object target, string fieldName, object value) {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new AssertionException("Expected reflected member was not found.");

            field.SetValue(target, value);
        }

        private static T GetPrivateField<T>(object target, string fieldName) {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new AssertionException("Expected reflected member was not found.");

            return field.GetValue(target).Should().BeOfType<T>().Which;
        }
    }
}
