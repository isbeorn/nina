#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using NINA.CustomControlLibrary;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace NINA.Test.View {

    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public class LoadingControlBehaviorTest {

        [Test]
        public void DefaultLoadingVisualResources_AreFrozenAndShared() {
            LoadingControl loadingControl = new LoadingControl();
            AsyncProcessButton asyncProcessButton = new AsyncProcessButton();

            loadingControl.LoadingImage.IsFrozen.Should().BeTrue();
            loadingControl.LoadingImageBrush.IsFrozen.Should().BeTrue();
            asyncProcessButton.LoadingImage.Should().BeSameAs(loadingControl.LoadingImage);
            asyncProcessButton.LoadingImageBrush.Should().BeSameAs(loadingControl.LoadingImageBrush);
        }

        [Test]
        public void DefaultTemplate_CachesSpinnerVisualBeforeRotation() {
            LoadingControl loadingControl = new LoadingControl {
                Style = GetLoadingControlStyle(),
                Width = 40,
                Height = 40
            };

            loadingControl.ApplyTemplate();
            loadingControl.Measure(new Size(40, 40));
            loadingControl.Arrange(new Rect(0, 0, 40, 40));
            loadingControl.UpdateLayout();

            ControlTemplate template = loadingControl.Template.Should().NotBeNull().And.BeOfType<ControlTemplate>().Subject;
            Grid spinnerGrid = template.FindName("PART_Grid", loadingControl).Should().BeOfType<Grid>().Subject;
            BitmapCache cache = spinnerGrid.CacheMode.Should().BeOfType<BitmapCache>().Subject;

            cache.EnableClearType.Should().BeFalse();
            cache.RenderAtScale.Should().Be(1d);
            cache.SnapsToDevicePixels.Should().BeFalse();
        }

        [Test]
        public void VisibleSpinner_TurnsOnceInFiveSecondsWithFifteenFramesPerSecond() {
            LoadingControl spinner = new LoadingControl();
            Stopwatch sinceStart = Stopwatch.StartNew();
            using HwndSource window = Show(spinner);
            TimeSpan startLimit = sinceStart.Elapsed;
            RotateTransform rotation = RotationOf(spinner);
            int frames = 0;
            rotation.Changed += (_, _) => frames++;

            Pump(TimeSpan.FromSeconds(1));
            double angle = rotation.Angle;
            double seconds = sinceStart.Elapsed.TotalSeconds;

            rotation.HasAnimatedProperties.Should().BeFalse("an active WPF animation starts a rendering pass at every refresh of the screen");
            angle.Should().BeInRange((seconds - startLimit.TotalSeconds - 0.5) * 72, seconds * 72);
            frames.Should().BeInRange(3, 16);
        }

        [Test]
        public void Spinner_HiddenAndShownAgain_StopsTheTimerAndStartsAtZero() {
            LoadingControl spinner = new LoadingControl();
            using HwndSource window = Show(spinner);
            Pump(TimeSpan.FromMilliseconds(400));
            LoadingControl.IsRotationTimerRunning.Should().BeTrue();

            spinner.Visibility = Visibility.Collapsed;
            PumpUntil(() => !LoadingControl.IsRotationTimerRunning);
            double hiddenAngle = RotationOf(spinner).Angle;
            Pump(TimeSpan.FromMilliseconds(200));
            RotationOf(spinner).Angle.Should().Be(hiddenAngle).And.BeGreaterThan(0);

            spinner.Visibility = Visibility.Visible;
            RotationOf(spinner).Angle.Should().Be(0);
            LoadingControl.IsRotationTimerRunning.Should().BeTrue();
            PumpUntil(() => RotationOf(spinner).Angle > 0);
        }

        [Test]
        public void Spinner_HiddenAndShownWithinOneFrame_TurnsOnlyOncePerFrame() {
            LoadingControl spinner = new LoadingControl();
            using HwndSource window = Show(spinner);

            for (int i = 0; i < 20; i++) {
                spinner.Visibility = Visibility.Hidden;
                spinner.Visibility = Visibility.Visible;
            }

            int frames = 0;
            RotationOf(spinner).Changed += (_, _) => frames++;
            Pump(TimeSpan.FromMilliseconds(500));

            frames.Should().BeInRange(1, 9);
        }

        [Test]
        public void SpinnersInTwoWindows_ClosingTheFirst_KeepsTheSecondTurningUntilItCloses() {
            LoadingControl first = new LoadingControl();
            LoadingControl second = new LoadingControl();
            HwndSource firstWindow = Show(first);
            HwndSource secondWindow = Show(second);
            PumpUntil(() => RotationOf(first).Angle > 0 && RotationOf(second).Angle > 0);

            firstWindow.Dispose();
            Pump(TimeSpan.FromMilliseconds(100));
            double angle = RotationOf(second).Angle;
            double closedAngle = RotationOf(first).Angle;
            PumpUntil(() => RotationOf(second).Angle > angle);
            RotationOf(first).Angle.Should().Be(closedAngle);

            secondWindow.Dispose();
            PumpUntil(() => !LoadingControl.IsRotationTimerRunning);
        }

        [Test]
        public void ClosedWindow_IsReleasedWhileAnotherSpinnerTurns() {
            LoadingControl other = new LoadingControl();
            using HwndSource window = Show(other);
            (WeakReference spinner, WeakReference content) = ShowAndClose();

            PumpUntil(() => {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                return !spinner.IsAlive && !content.IsAlive;
            });

            LoadingControl.IsRotationTimerRunning.Should().BeTrue();
        }

        [Test]
        public void SpinnerOnAnotherThread_HasItsOwnTimer() {
            using HwndSource window = Show(new LoadingControl());
            bool turned = false;
            Thread thread = new Thread(() => {
                LoadingControl spinner = new LoadingControl();
                using HwndSource otherWindow = Show(spinner);
                PumpUntil(() => RotationOf(spinner).Angle > 0);
                turned = true;
            });
            thread.SetApartmentState(ApartmentState.STA);

            thread.Start();
            thread.Join(TimeSpan.FromSeconds(20)).Should().BeTrue();

            turned.Should().BeTrue();
        }

        [Test]
        public void TemplateOfAPlugin_KeepsItsOwnAnimationAndNeedsNoTimer() {
            const string xaml = """
                <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                    <Grid x:Name="PART_Grid"><Grid.RenderTransform><RotateTransform /></Grid.RenderTransform></Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property="IsVisible" Value="True"><Trigger.EnterActions><BeginStoryboard><Storyboard>
                            <DoubleAnimation Storyboard.TargetName="PART_Grid" Storyboard.TargetProperty="(UIElement.RenderTransform).(RotateTransform.Angle)" From="10" To="350" Duration="0:0:5" />
                        </Storyboard></BeginStoryboard></Trigger.EnterActions></Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
                """;
            LoadingControl spinner = new LoadingControl {
                Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml)
            };
            using HwndSource window = Show(spinner);

            PumpUntil(() => RotationOf(spinner).Angle > 10);

            LoadingControl.IsRotationTimerRunning.Should().BeFalse();
        }

        [Test]
        public void AsyncProcessButton_TurnsItsSpinnerOnlyWhileTheCommandRuns() {
            TaskCompletionSource work = new TaskCompletionSource();
            AsyncRelayCommand command = new AsyncRelayCommand(() => work.Task);
            using HwndSource window = Show(new AsyncProcessButton { Command = command });
            Pump(TimeSpan.FromMilliseconds(100));
            LoadingControl.IsRotationTimerRunning.Should().BeFalse();

            command.Execute(null);
            PumpUntil(() => LoadingControl.IsRotationTimerRunning);
            work.SetResult();

            PumpUntil(() => !LoadingControl.IsRotationTimerRunning);
        }

        // The native window stays hidden. WPF still treats its content as visible.
        private static HwndSource Show(FrameworkElement content) {
            HwndSource window = new HwndSource(new HwndSourceParameters(nameof(LoadingControlBehaviorTest), 100, 100) { WindowStyle = 0 }) {
                RootVisual = new Border { Child = content }
            };
            content.UpdateLayout();

            return window;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (WeakReference Spinner, WeakReference Content) ShowAndClose() {
            LoadingControl spinner = new LoadingControl();
            using HwndSource window = Show(spinner);
            PumpUntil(() => RotationOf(spinner).Angle > 0);

            return (new WeakReference(spinner), new WeakReference(window.RootVisual));
        }

        private static RotateTransform RotationOf(LoadingControl spinner) =>
            (RotateTransform)((Grid)spinner.Template.FindName("PART_Grid", spinner)).RenderTransform;

        private static void Pump(TimeSpan duration) {
            Stopwatch stopwatch = Stopwatch.StartNew();
            PumpUntil(() => stopwatch.Elapsed >= duration);
        }

        private static void PumpUntil(Func<bool> completed) {
            DispatcherFrame frame = new DispatcherFrame();
            Stopwatch stopwatch = Stopwatch.StartNew();
            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(5) };
            timer.Tick += (_, _) => {
                if (completed() || stopwatch.Elapsed > TimeSpan.FromSeconds(10)) {
                    frame.Continue = false;
                }
            };

            timer.Start();
            Dispatcher.PushFrame(frame);
            timer.Stop();
            completed().Should().BeTrue();
        }

        private static Style GetLoadingControlStyle() {
            ResourceDictionary resourceDictionary = new ResourceDictionary {
                Source = new Uri("/NINA.CustomControlLibrary;component/Themes/Generic.xaml", UriKind.Relative)
            };

            return resourceDictionary[typeof(LoadingControl)].Should().BeOfType<Style>().Subject;
        }
    }
}
