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

namespace NINA.UITest {

    /// <summary>
    /// The instruction lists placeholders until a switch is connected. It has to keep its switch through every change of that list.
    /// </summary>
    [TestFixture]
    public class SetSwitchValueTest : NinaTest {
        private const string HubId = "NINA.Switch.Hub";

        private SwitchSimulator switches = null!;
        private string directory = null!;

        [SetUp]
        public void SetUp() {
            switches = new SwitchSimulator();
            directory = Directory.CreateTempSubdirectory("NINA.UITest.").FullName;
        }

        [TearDown]
        public void TearDown() {
            switches.Dispose();
            Directory.Delete(directory, true);
        }

        // The hub lists the four switches of the first device before the ones of the second
        [TestCase(false, 2, 1, 3)]
        [TestCase(true, 6, 2, 5)]
        [Category(LocalOnly)]
        public void KeepsItsSwitchWhileDevicesConnectAndDisconnect(bool hub, int first, int second, int third) {
            StartWithInstruction(GetAsset());
            SelectSwitchDevice(hub);

            // Selected before the first connection
            SelectSwitch(first);
            Connect();
            ExpectSwitch(first);
            Disconnect();
            ExpectPlaceholder(first);
            Connect();
            ExpectSwitch(first);

            // Replaced while disconnected
            Disconnect();
            ExpectPlaceholder(first);
            SelectSwitch(second);
            ExpectPlaceholder(second);
            Connect();
            ExpectSwitch(second);

            // Replaced while connected
            SelectSwitch(third);
            Disconnect();
            ExpectPlaceholder(third);
            Connect();
            ExpectSwitch(third);

            OpenSequencer();
            Nina.Click("Sequencer_Advanced_Start");
            NinaApp.WaitUntil(() => switches.GetSwitchValue(third) == 1, $"{SwitchSimulator.GetSwitchName(third)} to be set");
            switches.GetSwitchValue(first).Should().Be(0);
            switches.GetSwitchValue(second).Should().Be(0);
            Nina.Get("Sequencer_Advanced_Start");

            CloseNina("MessageBox_Yes");
        }

        [TestCase(false, 2)]
        [TestCase(true, 6)]
        [Category(LocalOnly)]
        public void KeepsItsSwitchInASavedSequence(bool hub, int index) {
            string file = Path.Combine(directory, "saved.json");
            StartWithInstruction(GetAsset());
            SelectSwitchDevice(hub);
            SelectSwitch(index);
            Connect();
            ExpectSwitch(index);
            SaveSequence(file);
            CloseNina();

            StartWithInstruction(file);
            ExpectPlaceholder(index);
            SelectSwitchDevice(hub);
            Connect();
            ExpectSwitch(index);
            Disconnect();
            ExpectPlaceholder(index);
            CloseNina();
        }

        [Test]
        public void KeepsItsSwitchWhenItsDeviceMovesIntoTheHub() {
            StartWithInstruction(GetAsset());
            SelectSwitchDevice(hub: false);
            SelectSwitch(2);
            Connect();
            ExpectSwitch(2);
            Disconnect();

            SelectSwitchDevice(hub: true);
            Connect();
            ExpectSwitch(2);
            Disconnect();
            ExpectPlaceholder(2);

            CloseNina("MessageBox_Yes");
        }

        private static string GetAsset() => Path.Combine(AppContext.BaseDirectory, "Assets", "switch-sequence.json");

        private void StartWithInstruction(string sequenceFile) {
            StartNina(switches, "--sequencefile", sequenceFile);
            OpenSequencer();
            Nina.Click("Sequencer_Navigation_Advanced");
        }

        private void OpenSequencer() => Nina.SelectTab("Main_Tab_Sequencer");

        private void OpenEquipment() {
            Nina.SelectTab("Main_Tab_Equipment");
            Nina.SelectTab("Equipment_Tab_Switch");
        }

        private void SelectSwitchDevice(bool hub) {
            OpenEquipment();
            Nina.SelectDevice("Equipment_Switch", hub ? HubId : SwitchSimulator.GetDeviceId(0));
        }

        private void Connect() {
            OpenEquipment();
            Nina.Click("Equipment_Switch_Connect");
            Nina.Get("Equipment_Switch_Disconnect");
        }

        private void Disconnect() {
            OpenEquipment();
            Nina.Click("Equipment_Switch_Disconnect");
            Nina.Get("Equipment_Switch_Connect");
        }

        private void SelectSwitch(int index) {
            OpenSequencer();
            Nina.SelectItem("Sequencer_SetSwitchValue_Switch", index);
        }

        private void ExpectSwitch(int index) => ExpectSelection(SwitchSimulator.GetSwitchName(index));

        private void ExpectPlaceholder(int index) => ExpectSelection($"Switch {index + 1}");

        private void ExpectSelection(string name) {
            OpenSequencer();
            Nina.WaitForSelection("Sequencer_SetSwitchValue_Switch", name);
        }

        private void SaveSequence(string file) {
            Nina.Click("Sequencer_Advanced_Save");
            Nina.SaveFile(file);
            NinaApp.WaitUntil(() => File.Exists(file), "the saved sequence");
        }
    }
}
