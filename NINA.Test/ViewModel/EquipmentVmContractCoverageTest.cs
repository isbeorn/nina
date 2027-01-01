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
using NINA.Equipment.Interfaces.ViewModel;
using NINA.WPF.Base.ViewModel;
using NINA.WPF.Base.ViewModel.Equipment.Camera;
using NINA.WPF.Base.ViewModel.Equipment.Dome;
using NINA.WPF.Base.ViewModel.Equipment.FilterWheel;
using NINA.WPF.Base.ViewModel.Equipment.FlatDevice;
using NINA.WPF.Base.ViewModel.Equipment.Focuser;
using NINA.WPF.Base.ViewModel.Equipment.Guider;
using NINA.WPF.Base.ViewModel.Equipment.Rotator;
using NINA.WPF.Base.ViewModel.Equipment.SafetyMonitor;
using NINA.WPF.Base.ViewModel.Equipment.Switch;
using NINA.WPF.Base.ViewModel.Equipment.Telescope;
using NINA.WPF.Base.ViewModel.Equipment.WeatherData;

namespace NINA.Test.ViewModel {

    [TestFixture]
    public class EquipmentVmContractCoverageTest {

        /// <summary>
        /// Verifies the complete concrete IDockableVM surface in NINA.WPF.Base so the test suite inventory fails when a new dockable VM is added without deliberate coverage.
        /// This protects the coverage goal by making the expected dockable view-model set explicit.
        /// </summary>
        [Test]
        public void ConcreteDockableVmTypes_MatchExpectedCoverageInventory() {
            Type[] expectedTypes = {
                typeof(DockableVM),
                typeof(CameraVM),
                typeof(DomeVM),
                typeof(FilterWheelVM),
                typeof(FlatDeviceVM),
                typeof(FocuserVM),
                typeof(GuiderVM),
                typeof(RotatorVM),
                typeof(SafetyMonitorVM),
                typeof(SwitchVM),
                typeof(TelescopeVM),
                typeof(WeatherDataVM)
            };

            Type[] actualTypes = typeof(DockableVM).Assembly.GetTypes()
                .Where(type => typeof(IDockableVM).IsAssignableFrom(type) && type is { IsClass: true, IsAbstract: false })
                .OrderBy(type => type.FullName)
                .ToArray();

            actualTypes.Should().BeEquivalentTo(expectedTypes);
        }

        /// <summary>
        /// Verifies the complete concrete IDeviceVM surface in NINA.WPF.Base so each equipment mediator handler remains covered by focused tests.
        /// This protects the common connect, disconnect, broadcast, and command-forwarding contract shared by equipment VMs.
        /// </summary>
        [Test]
        public void ConcreteDeviceVmTypes_MatchExpectedCoverageInventory() {
            Type[] expectedTypes = {
                typeof(CameraVM),
                typeof(DomeVM),
                typeof(FilterWheelVM),
                typeof(FlatDeviceVM),
                typeof(FocuserVM),
                typeof(GuiderVM),
                typeof(RotatorVM),
                typeof(SafetyMonitorVM),
                typeof(SwitchVM),
                typeof(TelescopeVM),
                typeof(WeatherDataVM)
            };

            Type[] actualTypes = typeof(DockableVM).Assembly.GetTypes()
                .Where(type => type is { IsClass: true, IsAbstract: false } && ImplementsDeviceVm(type))
                .OrderBy(type => type.FullName)
                .ToArray();

            actualTypes.Should().BeEquivalentTo(expectedTypes);
        }

        private static bool ImplementsDeviceVm(Type type) {
            return type.GetInterfaces().Any(interfaceType =>
                interfaceType.IsGenericType &&
                interfaceType.GetGenericTypeDefinition() == typeof(IDeviceVM<>));
        }
    }
}
