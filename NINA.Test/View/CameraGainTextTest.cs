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
using NINA.Core.Locale;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Interfaces;
using NINA.View;
using NINA.View.Equipment;
using System.ComponentModel;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    [SingleThreaded]
    public class CameraGainTextTest {
        private PluginViewResources resources = null!;

        [SetUp]
        public void SetUp() {
            resources = new PluginViewResources();
            foreach (string style in new[] { "Slider", "Expander", "StepperControl", "CancellableButton", "SplitButton", "RepeatButton", "ToggleButton" }) {
                Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary {
                    Source = new Uri($"/NINA.WPF.Base;component/Resources/Styles/{style}.xaml", UriKind.Relative)
                });
            }
        }

        [TearDown]
        public void TearDown() {
            resources.Dispose();
        }

        [TestCase(typeof(AnchorableCameraView))]
        [TestCase(typeof(CameraView))]
        public void GainCanBeSet_ShowsThePolledValuesWithoutAskingTheCamera(Type viewType) {
            var camera = CreateCamera();
            var info = new CameraInfo { Connected = true, CanGetGain = true, CanSetGain = true, Gain = 120, Offset = 8 };
            var view = CreateView(viewType, camera.Object, info);

            GetText(view, "LblGain").Should().Be("120");
            GetText(view, "LblOffset").Should().Be("8");

            info.Gain = 130;
            info.Offset = 9;
            camera.Raise(x => x.PropertyChanged += null, new PropertyChangedEventArgs(string.Empty));
            Update(view);

            GetText(view, "LblGain").Should().Be("130");
            GetText(view, "LblOffset").Should().Be("9");
            camera.VerifyGet(x => x.Gain, Times.Never);
            camera.VerifyGet(x => x.Offset, Times.Never);
        }

        [TestCase(typeof(AnchorableCameraView))]
        [TestCase(typeof(CameraView))]
        public void GainIsReadOnly_ShowsTheGainOfTheCamera(Type viewType) {
            var info = new CameraInfo { Connected = true, CanGetGain = true, CanSetGain = false, Gain = -1 };

            var view = CreateView(viewType, CreateCamera().Object, info);

            GetText(view, "LblGain").Should().Be("99");
        }

        private static Mock<ICamera> CreateCamera() {
            var camera = new Mock<ICamera>();
            camera.SetupGet(x => x.CanGetGain).Returns(true);
            camera.SetupGet(x => x.CanSetOffset).Returns(true);
            camera.SetupGet(x => x.Gain).Returns(99);
            camera.SetupGet(x => x.Offset).Returns(99);

            return camera;
        }

        private static UserControl CreateView(Type viewType, ICamera camera, CameraInfo info) {
            var view = (UserControl)Activator.CreateInstance(viewType)!;
            view.DataContext = new CameraViewData(camera, info);
            Update(view);

            return view;
        }

        private static void Update(UserControl view) {
            view.Measure(new Size(1200, 1200));
            view.Arrange(new Rect(0, 0, 1200, 1200));
            view.UpdateLayout();
            view.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        }

        private static string GetText(DependencyObject view, string label) {
            return FindPanels(view)
                .Where(panel => panel.Children.Count == 2 && panel.Children[0] is TextBlock text && text.Text == Loc.Instance[label])
                .Select(panel => ((TextBlock)panel.Children[1]).Text)
                .Single();
        }

        private static IEnumerable<Panel> FindPanels(DependencyObject root) {
            return LogicalTreeHelper.GetChildren(root)
                .OfType<DependencyObject>()
                .SelectMany(child => FindPanels(child).Concat(child is Panel panel ? [panel] : []));
        }

        public sealed record CameraViewData(ICamera Cam, CameraInfo CameraInfo);
    }
}
