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
using Newtonsoft.Json;
using NINA.Equipment.Equipment.MySwitch;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Sequencer.SequenceItem.Switch;
using NINA.Test.Sequencer.Editing;
using System.Collections.ObjectModel;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace NINA.Test.Sequencer.SequenceItem.Switch {

    /// <summary>
    /// Covers the ComboBox of the instruction, whose list is replaced when a switch connects or disconnects
    /// </summary>
    [TestFixture, Apartment(ApartmentState.STA), NonParallelizable]
    public class SetSwitchValueViewTest {
        private Mock<ISwitchMediator> switchMediatorMock;

        [SetUp]
        public void Setup() {
            switchMediatorMock = new Mock<ISwitchMediator>();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Validate_Connecting_ComboBoxKeepsSelection(bool hub) {
            using var scope = new CoreEditorTestScope();
            var info = new SwitchInfo() { Connected = false };
            switchMediatorMock.Setup(x => x.GetInfo()).Returns(() => info);
            var sut = new SetSwitchValue(switchMediatorMock.Object);
            var comboBox = ShowComboBox(scope, sut);
            ValidateInBackground(sut);
            comboBox.SelectedIndex = 2;

            info = CreateConnectedInfo(hub);
            ValidateInBackground(sut);

            comboBox.SelectedIndex.Should().Be(2);
            sut.SelectedSwitch.Should().BeSameAs(info.WritableSwitches[2]);
            sut.HubChannelId.Should().Be(2);

            ValidateInBackground(sut);

            comboBox.SelectedIndex.Should().Be(2);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Validate_SelectionChangedWhileDisconnected_ReplacesRememberedSwitch(bool hub) {
            using var scope = new CoreEditorTestScope();
            var info = CreateConnectedInfo(hub);
            switchMediatorMock.Setup(x => x.GetInfo()).Returns(() => info);
            var sut = new SetSwitchValue(switchMediatorMock.Object);
            var comboBox = ShowComboBox(scope, sut);
            ValidateInBackground(sut);
            sut.HubChannelId.Should().Be(0);

            info = new SwitchInfo() { Connected = false };
            ValidateInBackground(sut);
            comboBox.SelectedIndex = 2;
            ValidateInBackground(sut);

            comboBox.SelectedIndex.Should().Be(2);

            info = CreateConnectedInfo(hub);
            ValidateInBackground(sut);

            comboBox.SelectedIndex.Should().Be(2);
            sut.HubChannelId.Should().Be(2);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Validate_Disconnecting_ComboBoxKeepsSelectionAndRememberedSwitch(bool hub) {
            using var scope = new CoreEditorTestScope();
            var info = new SwitchInfo() { Connected = false };
            switchMediatorMock.Setup(x => x.GetInfo()).Returns(() => info);
            var sut = new SetSwitchValue(switchMediatorMock.Object);
            var comboBox = ShowComboBox(scope, sut);
            comboBox.SelectedIndex = 2;
            info = CreateConnectedInfo(hub);
            ValidateInBackground(sut);

            info = new SwitchInfo() { Connected = false };
            ValidateInBackground(sut);
            ValidateInBackground(sut);

            comboBox.SelectedIndex.Should().Be(2);
            sut.HubDeviceId.Should().Be("driver");
            sut.HubChannelId.Should().Be(2);

            info = CreateConnectedInfo(hub);
            ValidateInBackground(sut);

            comboBox.SelectedIndex.Should().Be(2);
            sut.SelectedSwitch.Should().BeSameAs(info.WritableSwitches[2]);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Validate_SelectionChangedBeforeDisconnectIsNoticed_ComboBoxKeepsSelection(bool hub) {
            using var scope = new CoreEditorTestScope();
            var info = CreateConnectedInfo(hub);
            switchMediatorMock.Setup(x => x.GetInfo()).Returns(() => info);
            var sut = new SetSwitchValue(switchMediatorMock.Object);
            var comboBox = ShowComboBox(scope, sut);
            ValidateInBackground(sut);

            // The list still contains the switches of the device
            info = new SwitchInfo() { Connected = false };
            comboBox.SelectedIndex = 2;
            ValidateInBackground(sut);
            comboBox.SelectedIndex.Should().Be(2);

            info = CreateConnectedInfo(hub);
            ValidateInBackground(sut);
            comboBox.SelectedIndex.Should().Be(2);
            sut.HubChannelId.Should().Be(2);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void Validate_ReloadedSequence_ComboBoxKeepsSelection(bool hub, bool selectWhileConnected) {
            using var scope = new CoreEditorTestScope();
            var info = selectWhileConnected ? CreateConnectedInfo(hub) : new SwitchInfo() { Connected = false };
            switchMediatorMock.Setup(x => x.GetInfo()).Returns(() => info);
            var saved = new SetSwitchValue(switchMediatorMock.Object);
            var comboBox = ShowComboBox(scope, saved);
            ValidateInBackground(saved);
            comboBox.SelectedIndex = 2;

            info = new SwitchInfo() { Connected = false };
            var sut = new SetSwitchValue(switchMediatorMock.Object);
            // Without its parent, which refers back to the instruction
            JsonConvert.PopulateObject(JsonConvert.SerializeObject(saved.Clone()), sut);
            comboBox = ShowComboBox(scope, sut);
            ValidateInBackground(sut);
            comboBox.SelectedIndex.Should().Be(2);

            info = CreateConnectedInfo(hub);
            ValidateInBackground(sut);
            comboBox.SelectedIndex.Should().Be(2);
            sut.HubChannelId.Should().Be(2);

            info = new SwitchInfo() { Connected = false };
            ValidateInBackground(sut);
            comboBox.SelectedIndex.Should().Be(2);
        }

        private static SwitchInfo CreateConnectedInfo(bool hub) {
            var switches = Enumerable.Range(0, 4).Select(i => {
                var channel = new Mock<IWritableSwitch>();
                channel.SetupGet(x => x.Id).Returns((short)i);
                channel.SetupGet(x => x.Name).Returns($"Item {i + 1}");
                channel.SetupGet(x => x.Maximum).Returns(1);
                if (hub) {
                    var identity = channel.As<ICompositeSwitchIdentity>();
                    identity.SetupGet(x => x.DeviceId).Returns("driver");
                    identity.SetupGet(x => x.ChannelId).Returns((short)i);
                }

                return channel.Object;
            }).ToList();

            return new SwitchInfo() {
                Connected = true,
                DeviceId = hub ? "hub" : "driver",
                WritableSwitches = new ReadOnlyCollection<IWritableSwitch>(switches)
            };
        }

        private static ComboBox ShowComboBox(CoreEditorTestScope scope, SetSwitchValue sut) {
            scope.Show(sut);
            return CoreEditorTestScope.Descendants<ComboBox>(scope.Host)
                .Single(x => x.GetBindingExpression(Selector.SelectedItemProperty)?.ResolvedSourcePropertyName == nameof(sut.SelectedSwitch));
        }

        private static void ValidateInBackground(SetSwitchValue sut) {
            // The sequencer validates on a background thread
            Task.Run(sut.Validate).Wait();
            CoreEditorTestScope.Drain();
        }
    }
}
