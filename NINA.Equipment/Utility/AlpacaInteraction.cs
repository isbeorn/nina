#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using ASCOM.Alpaca.Discovery;
using ASCOM.Common;
using ASCOM.Common.Alpaca;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyDome;
using NINA.Equipment.Equipment.MyFilterWheel;
using NINA.Equipment.Equipment.MyFlatDevice;
using NINA.Equipment.Equipment.MyFocuser;
using NINA.Equipment.Equipment.MyRotator;
using NINA.Equipment.Equipment.MySafetyMonitor;
using NINA.Equipment.Equipment.MySwitch.Ascom;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Equipment.MyWeatherData;
using NINA.Equipment.Interfaces;
using NINA.Image.ImageData;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Equipment.Utility {
    public class AlpacaInteraction {
        private static readonly object discoveryLock = new object();
        private static IAlpacaSettings discoverySettings;
        private static long discoveryStart;
        private static Task<List<AscomDevice>> discovery;

        private readonly IProfileService profileService;        

        public AlpacaInteraction(IProfileService profileService) {
            this.profileService = profileService;
            
        }

        /// <summary>
        /// The lists of all device types are usually filled at the same time and one discovery finds every type.
        /// Requests within the same second share it, as ten discoveries at once slow down the start of the application
        /// </summary>
        private async Task<List<AscomDevice>> Discover(DeviceTypes deviceType, CancellationToken token) {
            var settings = profileService.ActiveProfile.AlpacaSettings;
            Task<List<AscomDevice>> shared;

            lock (discoveryLock) {
                if (discovery?.IsCompleted != false || discoverySettings != settings || Environment.TickCount64 - discoveryStart > 1000) {
                    discoverySettings = settings;
                    discoveryStart = Environment.TickCount64;
                    discovery = AlpacaDiscovery.GetAscomDevicesAsync(null,
                                                                     numberOfPolls: settings.NumberOfPolls,
                                                                     pollInterval: settings.PollInterval,
                                                                     discoveryPort: settings.DiscoveryPort,
                                                                     discoveryDuration: settings.DiscoveryDuration,
                                                                     resolveDnsName: settings.ResolveDnsName,
                                                                     useIpV4: settings.UseIPv4,
                                                                     useIpV6: settings.UseIPv6,
                                                                     serviceType: settings.UseHttps ? ASCOM.Common.Alpaca.ServiceType.Https : ASCOM.Common.Alpaca.ServiceType.Http);
                }

                shared = discovery;
            }

            var devices = await shared.WaitAsync(token);
            return devices.Where(x => x.AscomDeviceType == deviceType).ToList();
        }

        public async Task<List<ICamera>> GetCameras(IExposureDataFactory exposureDataFactory, CancellationToken token) {
            var l = new List<ICamera>();
            var devices = await Discover(DeviceTypes.Camera, token);
            foreach (var device in devices) {
                try {
                    Logger.Info($"Discovered Alpaca Device {device.AscomDeviceName} - {device.UniqueId} @ {device.HostName} {device.IpAddress}:{device.IpPort} #{device.AlpacaDeviceNumber}");
                    l.Add(new AscomCamera(device, profileService, exposureDataFactory));
                } catch (Exception ex) {
                    Logger.Error("An error ocurred during creation of Alpaca Device", ex);
                }
            }

            l.Add(new AlpacaDirectCamera(profileService, exposureDataFactory));

            return l;
        }

        public async Task<List<ITelescope>> GetTelescopes(CancellationToken token) {
            var l = new List<ITelescope>();
            var devices = await Discover(DeviceTypes.Telescope, token);
            foreach (var device in devices) {
                try {
                    Logger.Info($"Discovered Alpaca Device {device.AscomDeviceName} - {device.UniqueId} @ {device.HostName} {device.IpAddress}:{device.IpPort} #{device.AlpacaDeviceNumber}");
                    l.Add(new AscomTelescope(device, profileService));
                } catch (Exception ex) {
                    Logger.Error("An error ocurred during creation of Alpaca Device", ex);
                }
            }

            l.Add(new AlpacaDirectTelescope(profileService));

            return l;
        }

        public async Task<List<IFilterWheel>> GetFilterWheels(CancellationToken token) {
            var l = new List<IFilterWheel>();
            var devices = await Discover(DeviceTypes.FilterWheel, token);
            foreach (var device in devices) {
                try {
                    Logger.Info($"Discovered Alpaca Device {device.AscomDeviceName} - {device.UniqueId} @ {device.HostName} {device.IpAddress}:{device.IpPort} #{device.AlpacaDeviceNumber}");
                    l.Add(new AscomFilterWheel(device, profileService));
                } catch (Exception ex) {
                    Logger.Error("An error ocurred during creation of Alpaca Device", ex);
                }
            }

            l.Add(new AlpacaDirectFilterWheel(profileService));

            return l;
        }

        public async Task<List<IRotator>> GetRotators(CancellationToken token) {
            var l = new List<IRotator>();
            var devices = await Discover(DeviceTypes.Rotator, token);
            foreach (var device in devices) {
                try {
                    Logger.Info($"Discovered Alpaca Device {device.AscomDeviceName} - {device.UniqueId} @ {device.HostName} {device.IpAddress}:{device.IpPort} #{device.AlpacaDeviceNumber}");
                    l.Add(new AscomRotator(device));
                } catch (Exception ex) {
                    Logger.Error("An error ocurred during creation of Alpaca Device", ex);
                }
            }

            l.Add(new AlpacaDirectRotator(profileService));

            return l;
        }

        public async Task<List<ISafetyMonitor>> GetSafetyMonitors(CancellationToken token) {
            var l = new List<ISafetyMonitor>();
            var devices = await Discover(DeviceTypes.SafetyMonitor, token);
            foreach (var device in devices) {
                try {
                    Logger.Info($"Discovered Alpaca Device {device.AscomDeviceName} - {device.UniqueId} @ {device.HostName} {device.IpAddress}:{device.IpPort} #{device.AlpacaDeviceNumber}");
                    l.Add(new AscomSafetyMonitor(device));
                } catch (Exception ex) {
                    Logger.Error("An error ocurred during creation of Alpaca Device", ex);
                }
            }

            l.Add(new AlpacaDirectSafetyMonitor(profileService));

            return l;
        }

        public async Task<List<IFocuser>> GetFocusers(CancellationToken token) {
            var l = new List<IFocuser>();
            var devices = await Discover(DeviceTypes.Focuser, token);
            foreach (var device in devices) {
                try {
                    Logger.Info($"Discovered Alpaca Device {device.AscomDeviceName} - {device.UniqueId} @ {device.HostName} {device.IpAddress}:{device.IpPort} #{device.AlpacaDeviceNumber}");
                    l.Add(new AscomFocuser(device));
                } catch (Exception ex) {
                    Logger.Error("An error ocurred during creation of Alpaca Device", ex);
                }
            }

            l.Add(new AlpacaDirectFocuser(profileService));

            return l;
        }

        public async Task<List<ISwitchHub>> GetSwitches(CancellationToken token) {
            var l = new List<ISwitchHub>();
            var devices = await Discover(DeviceTypes.Switch, token);
            foreach (var device in devices) {
                try {
                    Logger.Info($"Discovered Alpaca Device {device.AscomDeviceName} - {device.UniqueId} @ {device.HostName} {device.IpAddress}:{device.IpPort} #{device.AlpacaDeviceNumber}");
                    l.Add(new AscomSwitchHub(device));
                } catch (Exception ex) {
                    Logger.Error("An error ocurred during creation of Alpaca Device", ex);
                }
            }

            l.Add(new AlpacaDirectSwitch(profileService));

            return l;
        }

        public async Task<List<IDome>> GetDomes(CancellationToken token) {
            var l = new List<IDome>();
            var devices = await Discover(DeviceTypes.Dome, token);
            foreach (var device in devices) {
                try {
                    Logger.Info($"Discovered Alpaca Device {device.AscomDeviceName} - {device.UniqueId} @ {device.HostName} {device.IpAddress}:{device.IpPort} #{device.AlpacaDeviceNumber}");
                    l.Add(new AscomDome(device));
                } catch (Exception ex) {
                    Logger.Error("An error ocurred during creation of Alpaca Device", ex);
                }
            }

            l.Add(new AlpacaDirectDome(profileService));

            return l;
        }

        public async Task<List<IFlatDevice>> GetCoverCalibrators(CancellationToken token) {
            var l = new List<IFlatDevice>();
            var devices = await Discover(DeviceTypes.CoverCalibrator, token);
            foreach (var device in devices) {
                try {
                    Logger.Info($"Discovered Alpaca Device {device.AscomDeviceName} - {device.UniqueId} @ {device.HostName} {device.IpAddress}:{device.IpPort} #{device.AlpacaDeviceNumber}");
                    l.Add(new AscomCoverCalibrator(device));
                } catch (Exception ex) {
                    Logger.Error("An error ocurred during creation of Alpaca Device", ex);
                }
            }

            l.Add(new AlpacaDirectCoverCalibrator(profileService));

            return l;
        }

        public async Task<List<IWeatherData>> GetWeatherDataSources(CancellationToken token) {
            var l = new List<IWeatherData>();
            var devices = await Discover(DeviceTypes.ObservingConditions, token);
            foreach (var device in devices) {
                try {
                    Logger.Info($"Discovered Alpaca Device {device.AscomDeviceName} - {device.UniqueId} @ {device.HostName} {device.IpAddress}:{device.IpPort} #{device.AlpacaDeviceNumber}");
                    l.Add(new AscomObservingConditions(device));
                } catch (Exception ex) {
                    Logger.Error("An error ocurred during creation of Alpaca Device", ex);
                }
            }

            l.Add(new AlpacaDirectObservingConditions(profileService));

            return l;
        }
    }
}
