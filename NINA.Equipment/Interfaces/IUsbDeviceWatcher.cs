#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Equipment.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NINA.Equipment.Interfaces {
    public interface IUsbDeviceWatcher : IDisposable {
        void Start();
        void Stop();
        event EventHandler<UsbDeviceEventArgs> DeviceInserted;
        event EventHandler<UsbDeviceEventArgs> DeviceRemoved;
    }

    public class UsbDeviceInfo {
        public UsbDeviceInfo(string deviceId, string pnpDeviceId, string description, string name, string manufacturer, string service, string status) {
            DeviceId = deviceId;
            PnpDeviceId = pnpDeviceId;
            Description = description;
            Name = name;
            Manufacturer = manufacturer;
            Service = service;
            Status = status;
        }

        public string DeviceId { get; }
        public string PnpDeviceId { get; }
        public string Description { get; }
        public string Name { get; }
        public string Manufacturer { get; }
        public string Service { get; }
        public string Status { get; }

        public override string ToString() {
            return $"DeviceId: {DeviceId}, PnpDeviceId: {PnpDeviceId}, Description: {Description}, Name: {Name}, Manufacturer: {Manufacturer}, Service: {Service}, Status: {Status}";
        }
    }

    public class UsbDeviceEventArgs : EventArgs {
        public UsbDeviceInfo DeviceInfo { get; }
        public UsbDeviceEventArgs(UsbDeviceInfo deviceInfo) {
            DeviceInfo = deviceInfo;
        }
    }
}
