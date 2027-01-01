#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Profile.Interfaces;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Equipment.Equipment.MyFilterWheel {
    public class MoravianIntegratedFilterWheel : BaseINPC, IFilterWheel {
        private readonly IProfileService profileService;
        private readonly ICameraMediator cameraMediator;
        private MoravianCamera moravianCamera;

        public MoravianIntegratedFilterWheel(
                IProfileService profileService,
                ICameraMediator cameraMediator,
                string serialNumber,
                string name,
                string category,
                string driverVersion,
                string firmwareVersion,
                string flashVersion) {
            this.profileService = profileService;
            this.cameraMediator = cameraMediator;

            Name = name;
            Category = category;
            DriverVersion = driverVersion;
            FirmwareVersion = firmwareVersion;
            FlashVersion = flashVersion;
            Description = serialNumber;
            DriverInfo = $"Native driver implementation for {category} Cameras";
            SerialNumber = serialNumber;
            Id = $"MoravianInstruments_{serialNumber}_IntegratedFW";
            DisplayName = $"{category} - {name} Integrated Filter Wheel ({(serialNumber.Length > 8 ? serialNumber[^8..] : serialNumber)})";
        }

        public int[] FocusOffsets => Filters.Select((x) => x.FocusOffset).ToArray();

        public string[] Names => Filters.Select((x) => x.Name).ToArray();

        public short Position {
            get => field;
            set {
                moravianCamera.SetFilter((uint)value);
                field = value;
            }
        }

        public AsyncObservableCollection<FilterInfo> Filters { get; private set { field = value; RaisePropertyChanged(); } }

        public bool HasSetupDialog => false;

        public string Id { get; }

        public string SerialNumber { get; }

        public string Name { get; }

        public string DisplayName { get; }

        public string Category { get; }

        public bool Connected {
            get => field && moravianCamera.Connected;
            set {
                field = value;
                RaisePropertyChanged();
            }
        }

        public string Description { get; }

        public string DriverInfo { get; }

        public string DriverVersion { get; }
        public string FirmwareVersion { get; }
        public string FlashVersion { get; }

        public IList<string> SupportedActions => new List<string>();


        public string Action(string actionName, string actionParameters) {
            throw new NotImplementedException();
        }

        public async Task<bool> Connect(CancellationToken token) {
            if (!cameraMediator.GetInfo().Connected || cameraMediator.GetDevice() is not MoravianCamera mc) {
                throw new InvalidOperationException($"Cannot connect {Category} integrated filter wheel. Camera must be connected first.");
            }

            if (Id != mc.Id + "_IntegratedFW") {
                // In case the connected camera is a different moravian camera than the one this filter wheel is attached to
                throw new InvalidOperationException($"Cannot connect {Category} integrated filter wheel when not connected to the corresponding camera.");
            }

            // Ensure we have the right instance
            moravianCamera = mc;
            var filters = moravianCamera.GetFilters();
            profileService.ActiveProfile.FilterWheelSettings.FilterWheelFilters = filters;
            Filters = filters;
            moravianCamera.ReinitFilterWheel();
            Position = 0;

            Connected = true;
            return true;
        }

        public void Disconnect() {
            moravianCamera = null;
            Connected = false;
        }

        public void SendCommandBlind(string command, bool raw = true) {
            throw new NotImplementedException();
        }

        public bool SendCommandBool(string command, bool raw = true) {
            throw new NotImplementedException();
        }

        public string SendCommandString(string command, bool raw = true) {
            throw new NotImplementedException();
        }

        public void SetupDialog() {
        }
    }
}
