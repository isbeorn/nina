#region "copyright"

/*
    Copyright (c) 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using FluentAssertions;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace NINA.Test.View {

    [TestFixture]
    public class AutomationIdXamlTest {
        private const string AttributeName = "AutomationProperties.AutomationId";

        private static readonly string[] XamlProjects = [
            "NINA",
            "NINA.Core",
            "NINA.CustomControlLibrary",
            "NINA.Sequencer",
            "NINA.WPF.Base"
        ];

        private static readonly Regex IdPattern = new Regex("^[A-Z][A-Za-z0-9]*(_[A-Z][A-Za-z0-9]*)+$");

        // Ids that existed before the naming rule
        private static readonly string[] LegacyIds = ["VerticalScrollBar", "HorizontalScrollBar"];

        // Copies for the collapsed and the expanded side bar, only one of them is visible at a time
        private static readonly string[] AlternativeIds = ["Main_StatusBar_ConnectAll", "Main_StatusBar_DisconnectAll"];

        // These bind the ids of their buttons to their own id
        private static readonly string[] ControlsWithDerivedIds = ["Connector", "ImageView", "CameraControlView"];

        private static readonly string[] ImportantIds = [
            "Main_Tab_Equipment",
            "Main_Tab_Sequencer",
            "Main_Tab_Imaging",
            "Main_Tab_Options",
            "Equipment_Tab_Camera",
            "Equipment_Camera",
            "Equipment_Telescope_Slew",
            "Equipment_Focuser_Move",
            "Equipment_FilterWheel_ChangeFilter",
            "Imaging_Snapshot_Start",
            "Imaging_Snapshot_ExposureTime",
            "Sequencer_Advanced_Start",
            "Sequencer_Advanced_Stop",
            "Sequencer_Simple_Start",
            "MessageBox_OK",
            "MessageBox_Yes",
            "Plugins_Details_Install"
        ];

        [Test]
        public void Ids_FollowTheNamingPattern() {
            IEnumerable<string> invalid = ReadIds()
                .Select(entry => entry.Id)
                .Where(id => !id.StartsWith('{') && !IdPattern.IsMatch(id) && !LegacyIds.Contains(id));

            invalid.Should().BeEmpty();
        }

        [Test]
        public void Ids_AreUniqueWithinAFileAndTemplate() {
            IEnumerable<string> duplicates = ReadIds()
                .Where(entry => !AlternativeIds.Contains(entry.Id))
                .GroupBy(entry => (entry.File, entry.Template, entry.Id))
                .Where(group => group.Count() > 1)
                .Select(group => $"{group.Key.File}: {group.Key.Id}");

            duplicates.Should().BeEmpty();
        }

        [Test]
        public void ImportantIds_Exist() {
            ReadIds().Select(entry => entry.Id).Should().Contain(ImportantIds);
        }

        [Test]
        public void ControlsWithDerivedIds_HaveAnIdWhereverTheyAreUsed() {
            IEnumerable<string> unnamed = ReadDocuments()
                .SelectMany(document => document.Xaml.Descendants()
                    .Where(element => ControlsWithDerivedIds.Contains(element.Name.LocalName)
                        && element.Attribute(AttributeName) == null)
                    .Select(element => $"{document.File}: {element.Name.LocalName}"));

            unnamed.Should().BeEmpty();
        }

        private static IEnumerable<(string File, XElement? Template, string Id)> ReadIds() {
            return ReadDocuments()
                .SelectMany(document => document.Xaml
                    .Descendants()
                    .Attributes(AttributeName)
                    .Select(attribute => (
                        document.File,
                        attribute.Parent!.Ancestors().FirstOrDefault(element => element.Name.LocalName.EndsWith("Template")),
                        attribute.Value)));
        }

        private static IEnumerable<(string File, XDocument Xaml)> ReadDocuments() {
            DirectoryInfo? root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "NINA.sln"))) {
                root = root.Parent;
            }
            root.Should().NotBeNull("the XAML sources are read from the repository");

            char separator = Path.DirectorySeparatorChar;
            return XamlProjects
                .SelectMany(project => Directory.EnumerateFiles(Path.Combine(root!.FullName, project), "*.xaml", SearchOption.AllDirectories))
                .Where(file => !file.Contains($"{separator}obj{separator}") && !file.Contains($"{separator}bin{separator}"))
                .Select(file => (Path.GetRelativePath(root!.FullName, file), XDocument.Load(file)));
        }
    }
}
