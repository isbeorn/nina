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
using NINA.Equipment.Interfaces;
using NINA.Equipment.SDK.CameraSDKs.PlayerOneSDK;
using NINA.Equipment.Utility;
using NINA.Profile.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NINA.Equipment.Equipment.MyFilterWheel {
    public class PlayerOneFilterWheel : BaseINPC, IFilterWheel {
        private int id;
        private IProfileService profileService;

        public PlayerOneFilterWheel(int idx, IProfileService profileService) {
            _ = PlayerOneFilterWheelSDK.POAGetPWProperties(idx, out var info);
            this.info = info;
            this.id = info.Handle;
            this.profileService = profileService;
        }

        public short InterfaceVersion => 1;

        public int[] FocusOffsets => this.Filters.Select((x) => x.FocusOffset).ToArray();

        public string[] Names => this.Filters.Select((x) => x.Name).ToArray();

        public IList<string> SupportedActions => new List<string>();
        private object lockObj = new object();
        public AsyncObservableCollection<FilterInfo> Filters {
            get {
                lock (lockObj) {
                    var filtersList = profileService.ActiveProfile.FilterWheelSettings.FilterWheelFilters;
                    var positions = info.PositionCount;

                    var filters = new FilterManager().SyncFiltersWithPositions(filtersList, positions);
                    profileService.ActiveProfile.FilterWheelSettings.FilterWheelFilters = filters;
                    return filters;
                }
            }
        }

        public bool HasSetupDialog { get; } = false;

        public string Id => $"{Category}_{Name}_{id}";

        public string Name => $"{info.Name}";
        public string DisplayName => Name;

        public string Category => "Player One";

        private bool _connected = false;
        private PlayerOneFilterWheelSDK.PWProperties info;

        public bool Connected {
            get => _connected;
            private set {
                _connected = value;
                RaisePropertyChanged();
            }
        }

        public string Description => "Native driver for PlayerOne filter wheels";

        public string DriverInfo => "Native driver for PlayerOne filter wheels";

        public string DriverVersion => "1.0";

        public short Position {
            get {
                var err = PlayerOneFilterWheelSDK.POAGetCurrentPosition(this.id, out var position);
                if (err == PlayerOneFilterWheelSDK.PWErrors.PW_OK) {
                    return (short)position;
                } else if (err == PlayerOneFilterWheelSDK.PWErrors.PW_ERROR_IS_MOVING) {
                    return -1;
                } else { 
                    Logger.Error($"PlayerOne FilterWheel Communication error to get position {err}");
                    return -1;
                }
            }

            set {
                var err = PlayerOneFilterWheelSDK.POAGotoPosition(this.id, value);
                if (err != PlayerOneFilterWheelSDK.PWErrors.PW_OK) {
                    Logger.Error($"PlayerOne FilterWheel Communication error during position change {err}");
                }
            }
        }

        public Task<bool> Connect(CancellationToken token) {
            return Task.Run(async () => {
                if (PlayerOneFilterWheelSDK.POAOpenPW(this.id) == PlayerOneFilterWheelSDK.PWErrors.PW_OK) {
                    Connected = true;

                    PlayerOneFilterWheelSDK.POAGetPWPropertiesByHandle(this.id, out var info);
                    this.info = info;

                    // Wait for the filter wheel to initialize
                    using (var cts = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                        cts.CancelAfter(TimeSpan.FromMinutes(2));
                        try {
                            while (Position == -1) {
                                await Task.Delay(500, cts.Token);
                            }
                        } catch { }
                    }

                    Unidirectional = profileService.ActiveProfile.FilterWheelSettings.Unidirectional;

                    Connected = true;
                    return true;
                } else {
                    Logger.Error("Failed to connect to PlayerOne FilterWheel");
                    return false;
                };
            });
        }

        public bool Unidirectional {
            get {
                if (Connected) {
                    _ = PlayerOneFilterWheelSDK.POAGetOneWay(this.id, out var unidirectional);
                    return unidirectional;
                }

                return false;
            }

            set {
                if (Connected) {
                    Logger.Info($"PlayerOne FilterWheel: Setting Unidirectional to {value}");

                    _ = PlayerOneFilterWheelSDK.POASetOneWay(this.id, value);
                    profileService.ActiveProfile.FilterWheelSettings.Unidirectional = value;
                    RaisePropertyChanged();
                }
            }
        }

        public void Disconnect() {
            _ = PlayerOneFilterWheelSDK.POAClosePW(this.id);
            this.Connected = false;
        }

        public void SetupDialog() {
        }

        public string Action(string actionName, string actionParameters) {
            throw new NotImplementedException();
        }

        public string SendCommandString(string command, bool raw) {
            throw new NotImplementedException();
        }

        public bool SendCommandBool(string command, bool raw) {
            throw new NotImplementedException();
        }

        public void SendCommandBlind(string command, bool raw) {
            throw new NotImplementedException();
        }
    }
}
