#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Astrometry;
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyCamera;
using NINA.Equipment.Equipment.MyDome;
using NINA.Equipment.Equipment.MyFlatDevice;
using NINA.Equipment.Equipment.MyFocuser;
using NINA.Equipment.Equipment.MyGuider;
using NINA.Equipment.Equipment.MyRotator;
using NINA.Equipment.Equipment.MySafetyMonitor;
using NINA.Equipment.Equipment.MySwitch;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Equipment.MyWeatherData;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Image.Interfaces;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Logic.SymbolFunctions;
using NINA.WPF.Base.ViewModel;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Documents;
using System.Windows.Input;
using static NINA.Sequencer.Logic.Symbol;

namespace NINA.Sequencer.Logic {

    public class SymbolBroker : DockableVM, ISymbolBrokerProviderApi, ITelescopeConsumer, ISwitchConsumer, IWeatherDataConsumer, IFocuserConsumer, IFilterWheelConsumer,
        IDomeConsumer, ISafetyMonitorConsumer, ICameraConsumer, IFlatDeviceConsumer, IRotatorConsumer, IGuiderConsumer {

        private static List<string> _symbolProviders =
            new List<string> { "NINA", "Image", "Dome", "Camera", "Mount", "Rotator", "Weather", "Gauge", "Switch", "Focuser", "Safety", "Filter", "FilterWheel", "FlatPanel", "Guider" };

        private static int _internalSymbolProviderCount = _symbolProviders.Count;

        private static string[] _weatherData = new string[] { "CloudCover", "DewPoint", "Humidity", "Pressure", "RainRate", "SkyBrightness", "SkyQuality", "SkyTemperature",
            "StarFWHM", "Temperature", "WindDirection", "WindGust", "WindSpeed"};

        private static Symbol[] CoverConstants = new Symbol[] {
            new Symbol("CoverUnknown", 0),
            new Symbol("CoverNeitherOpenNorClosed", 1),
            new Symbol("CoverClosed", 2),
            new Symbol("CoverOpen", 3),
            new Symbol("CoverError", 4),
            new Symbol("CoverNotPresent", 5)
        };

        private static Symbol[] PierConstants = new Symbol[] {
            new Symbol("PierUnknown", -1),
            new Symbol("PierEast", 0),
            new Symbol("PierWest", 1)
        };

        private static Symbol[] ShutterConstants = new Symbol[] {
            new Symbol("ShutterUnknown", -1),
            new Symbol("ShutterOpen", 0),
            new Symbol("ShutterClosed", 1),
            new Symbol("ShutterOpening", 2),
            new Symbol("ShutterClosing", 3),
            new Symbol("ShutterError", 4)
        };
        private readonly ConcurrentDictionary<string, IList<SymbolFunction>> _functions = new(StringComparer.OrdinalIgnoreCase);
        private readonly object _brokerStateLock = new object();

        private ICameraMediator _cameraMediator;
        private ConditionWatchdog _conditionWatchdog;
        private ConcurrentDictionary<string, IList<Symbol>> _dataSymbols = new ConcurrentDictionary<string, IList<Symbol>>();

        private IDomeMediator _domeMediator;
        private IFilterWheelMediator _filterWheelMediator;
        private IFlatDeviceMediator _flatMediator;
        private IFocuserMediator _focuserMediator;
        private IImagingMediator _imagingMediator;
        private IGuiderMediator _guiderMediator;
        private ConcurrentDictionary<string, IList<Symbol>> _hiddenSymbols = new ConcurrentDictionary<string, IList<Symbol>>();
        private readonly object _imageStatisticsPumpLock = new object();
        private bool _imageStatisticsPumpRunning;
        private (IImageData ImageData, long Version)? _pendingImageStatistics;
        private long _imageSymbolVersion;
        private ObserveAllCollection<FilterInfo> _watchedFilterList;

        private readonly ConcurrentDictionary<string, string> _providerOwnership = new ConcurrentDictionary<string, string>();

        private IProfileService _profileService;
        private IList<string> _providers = new List<string>();

        private ISafetyMonitorMediator _safetyMonitorMediator;
        private ISwitchMediator _switchMediator;
        private ITelescopeMediator _telescopeMediator;
        private IWeatherDataMediator _weatherDataMediator;
        private IRotatorMediator _rotatorMediator;
        public static readonly char DELIMITER = '_';
        public static readonly char QUALIFIED_DELIMITER = '.';

        /// <summary>
        /// Internal fallback for legacy expression construction paths that cannot receive
        /// an <see cref="ISymbolBroker"/> through constructor injection. Plugin and app code
        /// should use the injected <see cref="ISymbolBroker"/> service instead.
        /// </summary>
        internal static SymbolBroker Instance { get; private set; }

        public event EventHandler<SymbolChangedEventArgs> SymbolAdded;
        public event EventHandler<SymbolChangedEventArgs> SymbolUpdated;
        public event EventHandler<SymbolChangedEventArgs> SymbolRemoved;

        public SymbolBroker(IProfileService profileService, ISwitchMediator switchMediator, IWeatherDataMediator weatherDataMediator, ICameraMediator cameraMediator, IDomeMediator domeMediator,
                                                                                            IFlatDeviceMediator flatMediator, IFilterWheelMediator filterWheelMediator, IRotatorMediator rotatorMediator, ISafetyMonitorMediator safetyMonitorMediator,
            IFocuserMediator focuserMediator, ITelescopeMediator telescopeMediator, IGuiderMediator guiderMediator, IImagingMediator imagingMediator) : base(profileService) {
            _switchMediator = switchMediator;
            _weatherDataMediator = weatherDataMediator;
            _cameraMediator = cameraMediator;
            _domeMediator = domeMediator;
            _flatMediator = flatMediator;
            _filterWheelMediator = filterWheelMediator;
            _profileService = profileService;
            _rotatorMediator = rotatorMediator;
            _safetyMonitorMediator = safetyMonitorMediator;
            _focuserMediator = focuserMediator;
            _telescopeMediator = telescopeMediator;
            _imagingMediator = imagingMediator;
            _guiderMediator = guiderMediator;

            // Register the default Providers
            foreach (string provider in _symbolProviders) {
                RegisterSymbolProvider(provider);
            }
            InitializeCoreSymbols();
            InitializeProfileSymbols();
            SubscribeToProfileSymbols();
            // Register the core functions
            RegisterCoreFunctions();

            _imagingMediator.ImagePrepared += SetImageSymbols;

            _telescopeMediator.RegisterConsumer(this);
            _switchMediator.RegisterConsumer(this);
            _weatherDataMediator.RegisterConsumer(this);    
            _focuserMediator.RegisterConsumer(this);
            _domeMediator.RegisterConsumer(this);
            _safetyMonitorMediator.RegisterConsumer(this);
            _filterWheelMediator.RegisterConsumer(this);
            _cameraMediator.RegisterConsumer(this);
            _flatMediator.RegisterConsumer(this);
            _rotatorMediator.RegisterConsumer(this);
            _guiderMediator.RegisterConsumer(this);

            AddOrUpdateSymbol("NINA", "LastExternalScriptExitCode", 0);
            UpdateNINASymbols();
            _conditionWatchdog = new ConditionWatchdog(UpdateNINASymbols, TimeSpan.FromSeconds(3));
            _conditionWatchdog.Start();

            // This is a singleton, created once in CompositionRoot
            Instance = this;
        }

        private void InitializeCoreSymbols() {
            foreach (string symbol in new[] { "TargetName", "TargetRAJ2000", "TargetDecJ2000", "TargetPositionAngle" }) {
                AddOrUpdateSymbol("NINA", symbol, null);
            }

            foreach (string symbol in new[] {
                "HFR", "HFRStDev", "FWHM", "Eccentricity", "StarCount", "ImageId", "ExposureTime", "RMS", "Gain", "Offset", "ImageType",
                "Mean", "Median", "StDev", "MAD", "Min", "Max", "MinOccurrences", "MaxOccurrences"
            }) {
                AddOrUpdateSymbol("Image", symbol, null);
            }
            foreach (string symbol in new[] { "HFRPixels", "HFRArcseconds", "HFRStDevPixels", "HFRStDevArcseconds", "FWHMPixels", "FWHMArcseconds" }) {
                AddOrUpdateSymbol("Image", symbol, null, SymbolType.SYMBOL_HIDDEN);
            }

            AddOrUpdateSymbol("Mount", "Connected", null);
            foreach (string symbol in new[] { "Altitude", "Azimuth", "AtPark", "RightAscensionJ2000", "DeclinationJ2000" }) {
                AddOrUpdateSymbol("Mount", symbol, null);
            }
            AddOrUpdateSymbol("Mount", "SideOfPier", null, PierConstants);

            AddOrUpdateSymbol("Switch", "Connected", null);
            AddOrUpdateSymbol("Weather", "Connected", null);
            foreach (string symbol in _weatherData) {
                AddOrUpdateSymbol("Weather", SanitizeIdentifier(symbol), null);
            }

            AddOrUpdateSymbol("Focuser", "Connected", null);
            AddOrUpdateSymbol("Focuser", "Position", null);
            AddOrUpdateSymbol("Focuser", "Temperature", null);

            AddOrUpdateSymbol("FilterWheel", "Connected", null);
            AddOrUpdateSymbol("FilterWheel", "CurrentFilterIndex", null);

            AddOrUpdateSymbol("Dome", "Connected", null);
            AddOrUpdateSymbol("Dome", "ShutterStatus", null, ShutterConstants);
            AddOrUpdateSymbol("Dome", "Azimuth", null);
            AddOrUpdateSymbol("Dome", "Altitude", null);
            AddOrUpdateSymbol("Dome", "DomeAzimuth", null, SymbolType.SYMBOL_HIDDEN);
            AddOrUpdateSymbol("Dome", "DomeAltitude", null, SymbolType.SYMBOL_HIDDEN);

            AddOrUpdateSymbol("Safety", "Connected", null);
            AddOrUpdateSymbol("Safety", "IsSafe", null);

            AddOrUpdateSymbol("Camera", "Connected", null);
            foreach (string symbol in new[] { "Temperature", "TemperatureSetPoint", "CoolerOn", "CoolerPower" }) {
                AddOrUpdateSymbol("Camera", symbol, null);
            }
            foreach (string symbol in new[] { "PixelSize", "XSize", "YSize" }) {
                AddOrUpdateSymbol("Camera", symbol, null, SymbolType.SYMBOL_HIDDEN);
            }

            AddOrUpdateSymbol("FlatPanel", "Connected", null);
            AddOrUpdateSymbol("FlatPanel", "LightOn", null);
            AddOrUpdateSymbol("FlatPanel", "Brightness", null);
            AddOrUpdateSymbol("FlatPanel", "CoverState", null, CoverConstants);

            AddOrUpdateSymbol("Rotator", "Connected", null);
            AddOrUpdateSymbol("Rotator", "Position", null);
            AddOrUpdateSymbol("Rotator", "MechanicalPosition", null);

            AddOrUpdateSymbol("Guider", "Connected", null);
            foreach (string symbol in new[] { "RMSTotal", "RMSRA", "RMSDec", "PeakRA", "PeakDec" }) {
                AddOrUpdateSymbol("Guider", symbol, null);
            }
        }

        private void InitializeProfileSymbols() {
            var switchSettings = _profileService.ActiveProfile?.SwitchSettings;
            foreach (string symbol in switchSettings?.KnownReadonlySwitchSymbols ?? Enumerable.Empty<string>()) {
                AddOrUpdateSymbol("Gauge", symbol, null);
            }
            foreach (string symbol in switchSettings?.KnownWritableSwitchSymbols ?? Enumerable.Empty<string>()) {
                AddOrUpdateSymbol("Switch", symbol, null);
            }

            ReconcileFilterSymbols(isConnected: false);
        }

        private void SubscribeToProfileSymbols() {
            _profileService.ProfileChanged += ProfileService_ProfileChanged;
            UpdateWatchedFilterList();
        }

        private void UpdateWatchedFilterList() {
            if (_watchedFilterList != null) {
                _watchedFilterList.CollectionChanged -= FilterList_CollectionChanged;
            }

            _watchedFilterList = _profileService.ActiveProfile?.FilterWheelSettings?.FilterWheelFilters;
            if (_watchedFilterList != null) {
                _watchedFilterList.CollectionChanged += FilterList_CollectionChanged;
            }
        }

        private void ProfileService_ProfileChanged(object sender, EventArgs e) {
            RemoveAllSymbols("Gauge");
            RemoveAllSymbols("Switch", "Connected");
            RemoveAllSymbols("Filter");
            InitializeCoreSymbols();
            UpdateWatchedFilterList();
            InitializeProfileSymbols();
            _ = UpdateNINASymbols();
        }

        private void FilterList_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e) {
            bool isConnected = TryGetValue("FilterWheel_Connected", out object value) && value is true;
            ReconcileFilterSymbols(isConnected);
        }

        private void ReconcileFilterSymbols(bool isConnected) {
            var filters = _profileService.ActiveProfile?.FilterWheelSettings?.FilterWheelFilters ?? Enumerable.Empty<FilterInfo>();
            var desiredFilters = filters
                .Where(filter => filter != null)
                .GroupBy(filter => SanitizeIdentifier(filter.Name), StringComparer.OrdinalIgnoreCase)
                .Select(group => group.Last())
                .ToList();

            RemoveAllSymbols("Filter", desiredFilters.Select(filter => SanitizeIdentifier(filter.Name)).ToArray());
            foreach (FilterInfo filter in desiredFilters) {
                AddOrUpdateSymbol("Filter", SanitizeIdentifier(filter.Name), isConnected ? filter.Position : null);
            }
        }

        private void AddHiddenSymbol(string source, Symbol sym) {
            IList<Symbol> symList;
            if (!_hiddenSymbols.TryGetValue(source, out symList)) {
                symList = new List<Symbol>();
                _hiddenSymbols.TryAdd(source, symList);
            }
            symList.Add(sym);
        }

        public ISymbolProvider GetInternalProvider(string name) {
            for (int i = 0; i < _internalSymbolProviderCount; i++) {
                if (string.Equals(_symbolProviders[i], name, StringComparison.OrdinalIgnoreCase)) {
                    return new SymbolProvider(name, this);
                }
            }
            return null;
        }

        private void AddOrUpdateSymbol(string source, string token, object value) {
            AddOrUpdateSymbol(source, token, value, null, SymbolType.SYMBOL_NORMAL);
        }

        private void AddOrUpdateSymbol(string source, string token, object value, SymbolType type) {
            AddOrUpdateSymbol(source, token, value, null, type);
        }

        private void AddOrUpdateSymbol(string source, string token, object value, Symbol[] values) {
            AddOrUpdateSymbol(source, token, value, values, SymbolType.SYMBOL_NORMAL);
        }
        private void AddOrUpdateHiddenSymbol(string source, string token, object value, Symbol[] values) {
            AddOrUpdateSymbol(source, token, value, values, SymbolType.SYMBOL_HIDDEN);
        }

        private void AddOrUpdateSymbol(string source, string token, object value, Symbol[] values, SymbolType type) {
            List<SymbolChangedEventArgs> changes = new List<SymbolChangedEventArgs>();
            lock (_brokerStateLock) {
                AddOrUpdateSymbolCore(source, token, value, values, type, changes);
            }
            PublishSymbolChanges(changes);
        }

        private void AddOrUpdateSymbolCore(string source, string token, object value, Symbol[] values, SymbolType type, IList<SymbolChangedEventArgs> changes) {
            if (!_providers.Contains(source)) {
                _providers.Add(source);
            }

            if (!_dataSymbols.TryGetValue(token, out IList<Symbol> list)) {
                list = new List<Symbol>();
                _dataSymbols[token] = list;
                Symbol sym = new Symbol(token, value, source, values, type);
                if (type == SymbolType.SYMBOL_HIDDEN) {
                    AddHiddenSymbol(source, sym);
                }
                list.Add(sym);
                changes.Add(new SymbolChangedEventArgs(SymbolChangeKind.Added, CopySymbol(sym), null, value));
            } else {
                bool found = false;
                for (int idx = 0; idx < list.Count; idx++) {
                    Symbol s = list[idx];
                    if (s.Category == source) {
                        if (!Equals(s.Value, value)) {
                            object oldValue = s.Value;
                            s.Value = value;
                            changes.Add(new SymbolChangedEventArgs(SymbolChangeKind.Updated, CopySymbol(s), oldValue, value));
                        }
                        found = true;
                        break;
                    }
                }
                if (!found) {
                    Symbol sym = new Symbol(token, value, source, values, type);
                    if (type == SymbolType.SYMBOL_HIDDEN) {
                        AddHiddenSymbol(source, sym);
                    }
                    list.Add(sym);
                    changes.Add(new SymbolChangedEventArgs(SymbolChangeKind.Added, CopySymbol(sym), null, value));
                }
            }

            // Defined constants...
            if (values != null) {
                foreach (Symbol d in values) {
                    AddOrUpdateSymbolCore(source, d.Key, d.Value, null, SymbolType.SYMBOL_CONSTANT, changes);
                }
            }
        }

        private void PublishSymbolChanges(IEnumerable<SymbolChangedEventArgs> changes) {
            foreach (SymbolChangedEventArgs change in changes) {
                switch (change.ChangeKind) {
                    case SymbolChangeKind.Added:
                        SymbolEventPublisher.Publish(SymbolAdded, this, change, nameof(SymbolAdded));
                        break;
                    case SymbolChangeKind.Updated:
                        SymbolEventPublisher.Publish(SymbolUpdated, this, change, nameof(SymbolUpdated));
                        break;
                    case SymbolChangeKind.Removed:
                        SymbolEventPublisher.Publish(SymbolRemoved, this, change, nameof(SymbolRemoved));
                        break;
                }
            }
        }

        private SymbolFunction GetFunction(string key) {
            lock (_brokerStateLock) {
                // 1) Direct lookup - if exactly one function matches the key, return it.
                if (_functions.TryGetValue(key, out var list) && list.Count == 1) {
                    return list[0];
                }

                // 2) Prefer dot qualification, retaining underscores for legacy references.
                string prefix = null;
                char delimiter = key.Contains(QUALIFIED_DELIMITER) ? QUALIFIED_DELIMITER : DELIMITER;
                int delimiterIndex = key.IndexOf(delimiter);

                if (delimiterIndex > 0) {
                    var parts = key.Split(delimiter, 2);
                    if (parts.Length == 2) {
                        prefix = parts[0];
                        key = parts[1]; // lookup is performed on the key part
                    }
                }

                // 3) Lookup base key (after removing prefix if present).
                if (!_functions.TryGetValue(key, out list)) {
                    throw new ArgumentException("Function not found: " + key); // not found
                }

                // 4) If a prefix is available, use it to disambiguate between multiple functions.
                if (prefix != null) {
                    foreach (var f in list) {
                        if (f.Category == prefix) {
                            return f;
                        }
                    }
                }

                // 5) If only one symbol exists at this point, return it.
                if (list.Count == 1) {
                    return list[0];
                }

                // 6) Multiple symbols remain → ambiguous.
                throw new ArgumentException("Ambiguous function symbol: " + key);
            }
        }

        private bool GetSymbol(string key, out Symbol symbol) {
            lock (_brokerStateLock) {
                IList<Symbol> list;
                string prefix = null;

                if (_dataSymbols.TryGetValue(key, out list) && list.Count == 1) {
                    symbol = list[0];
                    return true;
                }

                char delimiter = key.Contains(QUALIFIED_DELIMITER) ? QUALIFIED_DELIMITER : DELIMITER;
                if (key.IndexOf(delimiter) > 0) {
                    string[] parts = key.Split(delimiter, 2);
                    if (parts.Length == 2) {
                        key = parts[1];
                        prefix = parts[0];
                    }
                }

                if (!_dataSymbols.TryGetValue(key, out list)) {
                    symbol = null;
                    return false;
                }

                if (prefix != null) {
                    foreach (Symbol kvp in list) {
                        if (kvp.Category == prefix) {
                            symbol = kvp;
                            return true;
                        }
                    }
                }

                // If the list has one item, we're done
                if (list.Count == 1) {
                    symbol = list[0];
                    if (!string.IsNullOrWhiteSpace(prefix) && !symbol.Key.Contains(prefix)) {
                        symbol = null;
                        return false;
                    }

                    return true;
                }

                // Ambiguous
                symbol = new AmbiguousSymbol(key, list);
                return false;
            }
        }

        private void RegisterCoreFunctions() {
            foreach (var fn in new MathFunctions(this)) {
                RegisterFunction(fn.Category, fn);
            }

            foreach (var fn in new LogicFunctions(this)) {
                RegisterFunction(fn.Category, fn);
            }

            foreach (var fn in new TimeFunctions(this)) {
                RegisterFunction(fn.Category, fn);
            }

            foreach (var fn in new StringFunctions(this)) {
                RegisterFunction(fn.Category, fn);
            }

            foreach (var fn in new UtilityFunctions(this)) {
                RegisterFunction(fn.Category, fn);
            }
        }

        private void RegisterFunction(string source, SymbolFunction function) {
            lock (_brokerStateLock) {
                if (source != function.Category) {
                    throw new ArgumentException("Function category does not match source provider.");
                }

                if (!_providers.Contains(source)) {
                    _providers.Add(source);
                }

                if (!_functions.ContainsKey(function.Key)) {
                    _functions[function.Key] = new List<SymbolFunction>();
                }

                if (_functions[function.Key].Any(x => x.Category == source)) {
                    throw new ArgumentException("Function symbol already registered: " + function.Key + " in category " + source);
                }

                _functions[function.Key].Add(function);
            }
        }

        private void RemoveAllSymbols(string source, params string[] keysToKeep) {
            List<SymbolChangedEventArgs> changes = new List<SymbolChangedEventArgs>();
            lock (_brokerStateLock) {
                int count = 0;
                var keysToRemove = new List<string>();
                HashSet<string> keysToKeepSet = keysToKeep?.Length > 0
                    ? new HashSet<string>(keysToKeep, StringComparer.OrdinalIgnoreCase)
                    : null;

                foreach (var kvp in _dataSymbols) {
                    var list = kvp.Value;

                    for (int i = list.Count - 1; i >= 0; i--) {
                        if (list[i].Category == source && keysToKeepSet?.Contains(list[i].Key) != true) {
                            Symbol removed = list[i];
                            changes.Add(new SymbolChangedEventArgs(SymbolChangeKind.Removed, CopySymbol(removed), removed.Value, null));
                            list.RemoveAt(i);
                            count++;
                        }
                    }

                    if (list.Count == 0) {
                        keysToRemove.Add(kvp.Key);
                    }
                }

                foreach (var key in keysToRemove) {
                    _dataSymbols.Remove(key, out _);
                }

                if (keysToKeepSet == null) {
                    _hiddenSymbols.Remove(source, out _);
                } else if (_hiddenSymbols.TryGetValue(source, out IList<Symbol> hiddenSymbols)) {
                    for (int i = hiddenSymbols.Count - 1; i >= 0; i--) {
                        if (!keysToKeepSet.Contains(hiddenSymbols[i].Key)) {
                            hiddenSymbols.RemoveAt(i);
                        }
                    }

                    if (hiddenSymbols.Count == 0) {
                        _hiddenSymbols.Remove(source, out _);
                    }
                }

                if (count > 0) {
                    Logger.Info($"Removing all symbols from: {source} ({count})");
                }
            }
            PublishSymbolChanges(changes);
        }

        private void UninitializeAllSymbols(string source, params string[] keysToKeep) {
            List<SymbolChangedEventArgs> changes = new List<SymbolChangedEventArgs>();
            HashSet<string> keysToKeepSet = keysToKeep?.Length > 0
                ? new HashSet<string>(keysToKeep, StringComparer.OrdinalIgnoreCase)
                : null;

            lock (_brokerStateLock) {
                foreach (IList<Symbol> symbols in _dataSymbols.Values) {
                    foreach (Symbol symbol in symbols) {
                        if (symbol.Category == source && keysToKeepSet?.Contains(symbol.Key) != true && symbol.Value != null) {
                            object oldValue = symbol.Value;
                            symbol.Value = null;
                            changes.Add(new SymbolChangedEventArgs(SymbolChangeKind.Updated, CopySymbol(symbol), oldValue, null));
                        }
                    }
                }
            }

            PublishSymbolChanges(changes);
        }

        private bool RemoveSymbol(string source, string key) {
            SymbolChangedEventArgs change = null;
            bool success;
            lock (_brokerStateLock) {
                IList<Symbol> list;

                if (!_dataSymbols.TryGetValue(key, out list)) {
                    return false;
                }

                if (list.Count == 1) {
                    if (list[0].Category == source) {
                        Symbol removed = list[0];
                        if (list[0].Type == SymbolType.SYMBOL_HIDDEN) {
                            RemoveHiddenSymbol(source, key);
                        }
                        _dataSymbols.Remove(key, out _);
                        change = new SymbolChangedEventArgs(SymbolChangeKind.Removed, CopySymbol(removed), removed.Value, null);
                        success = true;
                    } else {
                        success = false;
                    }
                } else {
                    Symbol toRemove = null;
                    foreach (var sym in list) {
                        if (sym.Category == source) {
                            toRemove = sym;
                            break;
                        }
                    }

                    if (toRemove != null) {
                        if (toRemove.Type == SymbolType.SYMBOL_HIDDEN) {
                            RemoveHiddenSymbol(source, key);
                        }
                        list.Remove(toRemove);
                        change = new SymbolChangedEventArgs(SymbolChangeKind.Removed, CopySymbol(toRemove), toRemove.Value, null);
                    }
                    success = true;
                }
            }
            if (change != null) {
                PublishSymbolChanges(new[] { change });
            }
            return success;
        }

        private void RemoveHiddenSymbol(string source, string key) {
            if (!_hiddenSymbols.TryGetValue(source, out IList<Symbol> list)) {
                return;
            }

            for (int i = list.Count - 1; i >= 0; i--) {
                if (list[i].Category == source && list[i].Key == key) {
                    list.RemoveAt(i);
                }
            }

            if (list.Count == 0) {
                _hiddenSymbols.Remove(source, out _);
            }
        }

        private Task UpdateNINASymbols() {
            var observer = new ObserverInfo() {
                Latitude = _profileService.ActiveProfile.AstrometrySettings.Latitude,
                Longitude = _profileService.ActiveProfile.AstrometrySettings.Longitude,
                Elevation = _profileService.ActiveProfile.AstrometrySettings.Elevation
            };

            NOVAS.SkyPosition sunPos = AstroUtil.GetSunPosition(DateTime.Now, observer);
            Coordinates sunCoords = new Coordinates(sunPos.RA, sunPos.Dec, Epoch.JNOW, Coordinates.RAType.Hours);
            TopocentricCoordinates tc = sunCoords.Transform(Angle.ByDegree(observer.Latitude), Angle.ByDegree(observer.Longitude), observer.Elevation);

            AddOrUpdateSymbol("NINA", "MoonAltitude", AstroUtil.GetMoonAltitude(DateTime.UtcNow, observer));
            AddOrUpdateSymbol("NINA", "MoonIllumination", AstroUtil.GetMoonIllumination(DateTime.Now, observer));
            AddOrUpdateSymbol("NINA", "SunAltitude", tc.Altitude.Degree);
            AddOrUpdateSymbol("NINA", "SunAzimuth", tc.Azimuth.Degree);

            double lst = AstroUtil.GetLocalSiderealTimeNow(_profileService.ActiveProfile.AstrometrySettings.Longitude);
            if (lst < 0) {
                lst = AstroUtil.EuclidianModulus(lst, 24);
            }
            AddOrUpdateSymbol("NINA", "LocalSiderealTime", lst);

            TimeSpan time = DateTime.UtcNow - Process.GetCurrentProcess().StartTime.ToUniversalTime();
            double timeSeconds = Math.Floor(time.TotalSeconds);
            AddOrUpdateSymbol("NINA", "Uptime", timeSeconds);

            AddOrUpdateSymbol("NINA", "ProfileName", _profileService.ActiveProfile.Name);
            AddOrUpdateSymbol("NINA", "ProfileId", _profileService.ActiveProfile.Id);

            return Task.CompletedTask;
        }

        // DATA SYMBOLS
        /// <summary>
        /// Converts a string into a valid NCalc identifier by replacing illegal characters with underscores.
        /// Valid identifiers must match: ^[a-zA-Z_][a-zA-Z0-9_]*$
        /// </summary>
        public static string SanitizeIdentifier(string str) {
            if (str == null) {
                return "__Null__";
            }

            if (str.Length == 0) {
                return "__Empty__";
            }

            StringBuilder sb = new StringBuilder();

            for (int i = 0; i < str.Length; i++) {
                char c = str[i];

                if (i == 0) {
                    // First character must be a letter or underscore
                    if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_') {
                        sb.Append(c);
                    } else if (c >= '0' && c <= '9') {
                        // If it starts with a digit, prefix with underscore
                        sb.Append('_');
                        sb.Append(c);
                    } else {
                        // Replace illegal first character with underscore
                        sb.Append('_');
                    }
                } else {
                    // Subsequent characters can be letters, digits, or underscores
                    if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_') {
                        sb.Append(c);
                    } else {
                        // Replace illegal characters with underscore
                        sb.Append('_');
                    }
                }
            }

            return sb.ToString();
        }

        public void AddOrUpdateSymbol(ISymbolProvider provider, string token, object value) {
            if (provider == null) {
                throw new ArgumentNullException(nameof(provider));
            }
            AddOrUpdateSymbol(provider.GetProviderName(), token, value);
        }

        public void AddOrUpdateSymbol(ISymbolProvider provider, string token, object value, Symbol[] values) {
            if (provider == null) {
                throw new ArgumentNullException(nameof(provider));
            }
            AddOrUpdateSymbol(provider.GetProviderName(), token, value, values);
        }

        public void AddOrUpdateHiddenSymbol(ISymbolProvider provider, string token, object value, Symbol[] values) {
            if (provider == null) {
                throw new ArgumentNullException(nameof(provider));
            }
            AddOrUpdateHiddenSymbol(provider.GetProviderName(), token, value, values);
        }

        public void Dispose() {
            _profileService.ProfileChanged -= ProfileService_ProfileChanged;
            if (_watchedFilterList != null) {
                _watchedFilterList.CollectionChanged -= FilterList_CollectionChanged;
                _watchedFilterList = null;
            }
        }

        public IReadOnlyCollection<SymbolFunction> GetFunctions() {
            lock (_brokerStateLock) {
                return _functions.Values.SelectMany(l => l).ToList();
            }
        }

        public IList<Symbol> GetHiddenSymbols(string source) {
            lock (_brokerStateLock) {
                if (_hiddenSymbols.TryGetValue(source, out IList<Symbol> syms)) {
                    return syms.Select(CopySymbol).ToList();
                }

                return null;
            }
        }

        private static Symbol CopySymbol(Symbol symbol) {
            return new Symbol(symbol.Key, symbol.Value, symbol.Category, symbol.Constants, symbol.Type);
        }

        public List<Symbol> GetSymbols() {
            lock (_brokerStateLock) {
                IList<Symbol> ss = new List<Symbol>();

                foreach (var kvp in _dataSymbols) {
                    IList<Symbol> sources = kvp.Value;
                    foreach (Symbol ds in sources) {
                        ss.Add(CopySymbol(ds));
                    }
                }
                return ss.Where(x => x.Type == SymbolType.SYMBOL_NORMAL).OrderBy(x => x.Category).ThenBy(x => x.Key).ToList();
            }
        }

        public void InvokeFunction(string name, ISymbolFunctionArguments args, out object result, out bool isVolatile) {
            result = null;
            isVolatile = false;

            var fn = GetFunction(name);

            fn.ValidateArgs(name, args);
            result = fn.Implementation(args);
            isVolatile = fn.IsVolatile;
        }

        public void RegisterFunction(ISymbolProvider symbolProvider, SymbolFunction symbolFunction) {
            RegisterFunction(symbolProvider.GetProviderName(), symbolFunction);
        }
        public ISymbolProvider RegisterSymbolProvider(string name) {
            lock (_brokerStateLock) {
                // Check if provider already exists
                if (_providers.Contains(name)) {
                    throw new ArgumentException($"Symbol provider '{name}' is already registered.");
                }

                var callingAssembly = Assembly.GetCallingAssembly();
                var provider = new SymbolProvider(name, this);

                // Track which assembly registered this provider
                _providerOwnership[name] = callingAssembly.FullName;
                _providers.Add(name);

                return provider;
            }
        }

        public bool IsProviderRegistered(string providerName) {
            if (string.IsNullOrWhiteSpace(providerName)) {
                return false;
            }

            lock (_brokerStateLock) {
                return _providers.Any(provider => string.Equals(provider, providerName, StringComparison.OrdinalIgnoreCase));
            }
        }

        public IReadOnlyCollection<ISymbolProvider> GetMyProviders() {
            var callingAssembly = Assembly.GetCallingAssembly();
            var assemblyName = callingAssembly.FullName;

            lock (_brokerStateLock) {
                var ownedProviders = _providerOwnership
                    .Where(kvp => kvp.Value == assemblyName)
                    .Select(kvp => kvp.Key)
                    .ToList();

                // Return the actual provider instances
                var result = new List<ISymbolProvider>();
                foreach (var providerName in ownedProviders) {
                    result.Add(new SymbolProvider(providerName, this));
                }

                return result.AsReadOnly();
            }
        }

        public bool RemoveSymbol(ISymbolProvider provider, string token) {
            if (provider == null) {
                throw new ArgumentNullException(nameof(provider));
            }

            return RemoveSymbol(provider.GetProviderName(), token);
        }

        public void SetImageSymbols(object sender, ImagePreparedEventArgs e) {
            var imageData = e.RenderedImage.RawImageData;
            var imageSymbolVersion = Interlocked.Increment(ref _imageSymbolVersion);
            UninitializeAllSymbols("Image");

            IStarDetectionAnalysis analysis = imageData.StarDetectionAnalysis;
            var imageMetaData = imageData.MetaData;

            double rms = 0;
            RMS recordedRMS = imageMetaData.Image.RecordedRMS;
            if (recordedRMS != null) {
                rms = recordedRMS.Total;
            }

            var arcsecPerPixel = GetArcsecPerPixel();
            // Expressions see an unmeasured HFR as 0. The analysis itself has to stay NaN, because file patterns, history and other consumers share it.
            AddOrUpdateStarMeasurementSymbols("HFR", analysis, "HFR", "HFRUnit", StarMeasurementUnit.Pixels, arcsecPerPixel, unmeasuredValue: 0);
            AddOrUpdateStarMeasurementSymbols("HFRStDev", analysis, "HFRStDev", "HFRStDevUnit", StarMeasurementUnit.Pixels, arcsecPerPixel);
            AddOrUpdateStarMeasurementSymbols("FWHM", analysis, "FWHM", "FWHMUnit", StarMeasurementUnit.Arcseconds, arcsecPerPixel);
            AddOrUpdateStarDetectionAnalysisSymbol("Eccentricity", analysis, "Eccentricity");
            AddOrUpdateSymbol("Image", "StarCount", analysis.DetectedStars);
            AddOrUpdateSymbol("Image", "ImageId", imageMetaData.Image.Id);
            AddOrUpdateSymbol("Image", "ExposureTime", imageMetaData.Image.ExposureTime);
            AddOrUpdateSymbol("Image", "RMS", rms);
            AddOrUpdateSymbol("Image", "Gain", imageMetaData.Camera.Gain);
            AddOrUpdateSymbol("Image", "Offset", imageMetaData.Camera.Offset);
            AddOrUpdateSymbol("Image", "ImageType", imageMetaData.Image.ImageType);

            if (imageData.Statistics != null) {
                QueueSetImageStatisticsSymbols(imageData, imageSymbolVersion);
            }
        }

        private void AddOrUpdateStarMeasurementSymbols(
            string symbol,
            IStarDetectionAnalysis analysis,
            string propertyName,
            string unitPropertyName,
            StarMeasurementUnit fallbackUnit,
            double arcsecPerPixel,
            double unmeasuredValue = double.NaN) {
            if (!TryGetStarDetectionAnalysisDouble(analysis, propertyName, out var value)) {
                return;
            }

            if (double.IsNaN(value)) {
                value = unmeasuredValue;
            }

            var unit = GetStarDetectionAnalysisUnit(analysis, unitPropertyName, fallbackUnit);
            AddOrUpdateSymbol("Image", symbol, Math.Round(value, 3));
            AddOrUpdateConvertedStarMeasurementSymbol(symbol + "Pixels", value, unit, StarMeasurementUnit.Pixels, arcsecPerPixel);
            AddOrUpdateConvertedStarMeasurementSymbol(symbol + "Arcseconds", value, unit, StarMeasurementUnit.Arcseconds, arcsecPerPixel);
        }

        private void AddOrUpdateConvertedStarMeasurementSymbol(
            string symbol,
            double value,
            StarMeasurementUnit sourceUnit,
            StarMeasurementUnit targetUnit,
            double arcsecPerPixel) {
            var convertedValue = StarMeasurementUnitConverter.TryConvert(value, sourceUnit, targetUnit, arcsecPerPixel, out var result)
                ? Math.Round(result, 3)
                : double.NaN;

            AddOrUpdateSymbol("Image", symbol, convertedValue, SymbolType.SYMBOL_HIDDEN);
        }

        private void AddOrUpdateStarDetectionAnalysisSymbol(string symbol, IStarDetectionAnalysis analysis, string propertyName) {
            if (TryGetStarDetectionAnalysisDouble(analysis, propertyName, out var value)) {
                AddOrUpdateSymbol("Image", symbol, Math.Round(value, 3));
            }
        }

        private static bool TryGetStarDetectionAnalysisDouble(IStarDetectionAnalysis analysis, string propertyName, out double value) {
            value = double.NaN;
            if (analysis == null) {
                return false;
            }

            var property = TypeDescriptor.GetProperties(analysis).Find(propertyName, false);
            if (property == null) {
                return false;
            }

            try {
                var rawValue = property.GetValue(analysis);
                if (rawValue == null) {
                    return false;
                }

                value = Convert.ToDouble(rawValue, CultureInfo.InvariantCulture);
                return true;
            } catch {
                return false;
            }
        }

        private static StarMeasurementUnit GetStarDetectionAnalysisUnit(IStarDetectionAnalysis analysis, string propertyName, StarMeasurementUnit fallbackUnit) {
            var property = TypeDescriptor.GetProperties(analysis).Find(propertyName, false);
            if (property == null) {
                return fallbackUnit;
            }

            try {
                var rawValue = property.GetValue(analysis);
                return TryGetStarMeasurementUnit(rawValue, out var unit)
                    ? unit
                    : fallbackUnit;
            } catch {
                return fallbackUnit;
            }
        }

        private static bool TryGetStarMeasurementUnit(object value, out StarMeasurementUnit result) {
            result = default;
            switch (value) {
                case StarMeasurementUnit starMeasurementUnit:
                    result = starMeasurementUnit;
                    return true;
                case string stringValue:
                    return Enum.TryParse(stringValue, ignoreCase: true, out result);
                case int intValue when Enum.IsDefined(typeof(StarMeasurementUnit), intValue):
                    result = (StarMeasurementUnit)intValue;
                    return true;
                default:
                    return false;
            }
        }

        private double GetArcsecPerPixel() {
            var pixelSize = _profileService.ActiveProfile?.CameraSettings?.PixelSize ?? double.NaN;
            var focalLength = _profileService.ActiveProfile?.TelescopeSettings?.FocalLength ?? double.NaN;

            if (double.IsNaN(pixelSize) || double.IsNaN(focalLength) || pixelSize <= 0 || focalLength <= 0) {
                return double.NaN;
            }

            return AstroUtil.ArcsecPerPixel(pixelSize, focalLength);
        }

        private void QueueSetImageStatisticsSymbols(IImageData imageData, long imageSymbolVersion) {
            lock (_imageStatisticsPumpLock) {
                _pendingImageStatistics = (imageData, imageSymbolVersion);
                if (_imageStatisticsPumpRunning) {
                    return;
                }
                _imageStatisticsPumpRunning = true;
            }

            _ = Task.Run(ProcessImageStatisticsQueueAsync);
        }

        private async Task ProcessImageStatisticsQueueAsync() {
            while (true) {
                (IImageData ImageData, long Version)? work;
                lock (_imageStatisticsPumpLock) {
                    work = _pendingImageStatistics;
                    _pendingImageStatistics = null;
                    if (work == null) {
                        _imageStatisticsPumpRunning = false;
                        return;
                    }
                }

                try {
                    if (work.Value.Version != Interlocked.Read(ref _imageSymbolVersion)) {
                        continue;
                    }
                    await SetImageStatisticsSymbolsAsync(work.Value.ImageData, work.Value.Version).ConfigureAwait(false);
                } catch (Exception ex) {
                    Logger.Error("Failed to update image statistics symbols", ex);
                }
            }
        }

        internal async Task SetImageStatisticsSymbolsAsync(IImageData imageData, long imageSymbolVersion) {
            var statistics = await imageData.Statistics.Task.ConfigureAwait(false);
            AddOrUpdateImageStatisticsSymbols(statistics, imageSymbolVersion);
        }

        private void AddOrUpdateImageStatisticsSymbols(IImageStatistics statistics, long imageSymbolVersion) {
            List<SymbolChangedEventArgs> changes = new List<SymbolChangedEventArgs>();
            lock (_brokerStateLock) {
                if (imageSymbolVersion != Interlocked.Read(ref _imageSymbolVersion)) {
                    return;
                }

                AddOrUpdateSymbolCore("Image", "Mean", statistics.Mean, null, SymbolType.SYMBOL_NORMAL, changes);
                AddOrUpdateSymbolCore("Image", "Median", statistics.Median, null, SymbolType.SYMBOL_NORMAL, changes);
                AddOrUpdateSymbolCore("Image", "StDev", statistics.StDev, null, SymbolType.SYMBOL_NORMAL, changes);
                AddOrUpdateSymbolCore("Image", "MAD", statistics.MedianAbsoluteDeviation, null, SymbolType.SYMBOL_NORMAL, changes);
                AddOrUpdateSymbolCore("Image", "Min", statistics.Min, null, SymbolType.SYMBOL_NORMAL, changes);
                AddOrUpdateSymbolCore("Image", "Max", statistics.Max, null, SymbolType.SYMBOL_NORMAL, changes);
                AddOrUpdateSymbolCore("Image", "MinOccurrences", statistics.MinOccurrences, null, SymbolType.SYMBOL_NORMAL, changes);
                AddOrUpdateSymbolCore("Image", "MaxOccurrences", statistics.MaxOccurrences, null, SymbolType.SYMBOL_NORMAL, changes);
            }

            PublishSymbolChanges(changes);
        }

        public bool TryGetSymbol(string key, out Symbol symbol) {
            Symbol sym;
            if (GetSymbol(key, out sym)) {
                symbol = sym;
                return true;
            } else if (sym is AmbiguousSymbol) {
                symbol = sym;
                return false;
            }
            symbol = null;
            return false;
        }
        public bool TryGetValue(string key, out object value) {
            Symbol d;
            if (GetSymbol(key, out d)) {
                Symbol sym = d as Symbol;
                if (sym != null) {
                    value = sym.Value;
                    return true;
                }
            } else {
                if (d is AmbiguousSymbol a) {
                    value = a;
                    return false;
                }
            }
            value = null;
            return false;
        }
        public void UpdateDeviceInfo(TelescopeInfo deviceInfo) {
            AddOrUpdateSymbol("Mount", "Connected", deviceInfo.Connected);
            if (deviceInfo.Connected) {                
                AddOrUpdateSymbol("Mount", "Altitude", deviceInfo.Altitude);
                AddOrUpdateSymbol("Mount", "Azimuth", deviceInfo.Azimuth);
                AddOrUpdateSymbol("Mount", "AtPark", deviceInfo.AtPark);

                Coordinates c = deviceInfo.Coordinates.Transform(Epoch.J2000);
                AddOrUpdateSymbol("Mount", "RightAscensionJ2000", c.RA);
                AddOrUpdateSymbol("Mount", "DeclinationJ2000", c.Dec);

                AddOrUpdateSymbol("Mount", "SideOfPier", (int)deviceInfo.SideOfPier, PierConstants);
            } else {
                UninitializeAllSymbols("Mount", "Connected");
            }
        }

        private static string GetSwitchExpressionName(ISwitch channel) {
            var expressionName = (channel as ICompositeSwitchIdentity)?.ExpressionName;
            return string.IsNullOrEmpty(expressionName) ? channel.Name : expressionName;
        }

        public void UpdateDeviceInfo(SwitchInfo deviceInfo) {
            AddOrUpdateSymbol("Switch", "Connected", deviceInfo.Connected);
            if (deviceInfo.Connected) {
                var readonlySwitches = deviceInfo.ReadonlySwitches ?? Enumerable.Empty<ISwitch>();
                var writableSwitches = deviceInfo.WritableSwitches ?? Enumerable.Empty<IWritableSwitch>();
                var readonlySymbols = readonlySwitches
                    .Select(sw => SanitizeIdentifier(GetSwitchExpressionName(sw)))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(symbol => symbol, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var writableSymbols = writableSwitches
                    .Select(sw => SanitizeIdentifier(GetSwitchExpressionName(sw)))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(symbol => symbol, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                RemoveAllSymbols("Gauge", readonlySymbols.ToArray());
                RemoveAllSymbols("Switch", writableSymbols.Prepend("Connected").ToArray());
                foreach (ISwitch sw in readonlySwitches) {
                    string key = SanitizeIdentifier(GetSwitchExpressionName(sw));
                    AddOrUpdateSymbol("Gauge", key, sw.Value);
                }
                foreach (IWritableSwitch sw in writableSwitches) {
                    string key = SanitizeIdentifier(GetSwitchExpressionName(sw));
                    AddOrUpdateSymbol("Switch", key, sw.Value);
                }

                var switchSettings = _profileService.ActiveProfile?.SwitchSettings;
                if (switchSettings != null) {
                    if (!(switchSettings.KnownReadonlySwitchSymbols ?? new List<string>()).SequenceEqual(readonlySymbols, StringComparer.OrdinalIgnoreCase)) {
                        switchSettings.KnownReadonlySwitchSymbols = readonlySymbols;
                    }
                    if (!(switchSettings.KnownWritableSwitchSymbols ?? new List<string>()).SequenceEqual(writableSymbols, StringComparer.OrdinalIgnoreCase)) {
                        switchSettings.KnownWritableSwitchSymbols = writableSymbols;
                    }
                }
            } else {
                UninitializeAllSymbols("Gauge");
                UninitializeAllSymbols("Switch", "Connected");
            }
        }

        public void UpdateDeviceInfo(WeatherDataInfo deviceInfo) {
            AddOrUpdateSymbol("Weather", "Connected", deviceInfo.Connected);
            if (deviceInfo.Connected) {
                foreach (string dataName in _weatherData) {
                    PropertyInfo info = deviceInfo.GetType().GetProperty(dataName);
                    object value = null;
                    if (info != null) {
                        object val = info.GetValue(deviceInfo);
                        if (val is double t && !Double.IsNaN(t)) {
                            value = Math.Round(t, 2);
                        }
                    }
                    AddOrUpdateSymbol("Weather", SanitizeIdentifier(dataName), value);
                }
            } else {
                UninitializeAllSymbols("Weather", "Connected");
            }
        }

        public void UpdateDeviceInfo(FocuserInfo deviceInfo) {
            AddOrUpdateSymbol("Focuser", "Connected", deviceInfo.Connected);
            if (deviceInfo.Connected) {
                AddOrUpdateSymbol("Focuser", "Position", deviceInfo.Position);
                AddOrUpdateSymbol("Focuser", "Temperature", deviceInfo.Temperature);
            } else {
                UninitializeAllSymbols("Focuser", "Connected");
            }
        }

        public void UpdateDeviceInfo(Equipment.Equipment.MyFilterWheel.FilterWheelInfo deviceInfo) {
            AddOrUpdateSymbol("FilterWheel", "Connected", deviceInfo.Connected);
            if (deviceInfo.Connected) {
                ReconcileFilterSymbols(isConnected: true);

                if (deviceInfo.SelectedFilter != null) {
                    AddOrUpdateSymbol("FilterWheel", "CurrentFilterIndex", deviceInfo.SelectedFilter.Position);
                } else {
                    AddOrUpdateSymbol("FilterWheel", "CurrentFilterIndex", null);
                }
            } else {
                ReconcileFilterSymbols(isConnected: false);
                AddOrUpdateSymbol("FilterWheel", "CurrentFilterIndex", null);
            }
        }

        public void UpdateDeviceInfo(DomeInfo deviceInfo) {
            AddOrUpdateSymbol("Dome", "Connected", deviceInfo.Connected);
            if (deviceInfo.Connected) {
                AddOrUpdateSymbol("Dome", "ShutterStatus", (int)deviceInfo.ShutterStatus, ShutterConstants);
                AddOrUpdateSymbol("Dome", "Azimuth", deviceInfo.Azimuth);
                AddOrUpdateSymbol("Dome", "Altitude", deviceInfo.Altitude);
                AddOrUpdateSymbol("Dome", "DomeAzimuth", deviceInfo.Azimuth, SymbolType.SYMBOL_HIDDEN);
                AddOrUpdateSymbol("Dome", "DomeAltitude", deviceInfo.Altitude, SymbolType.SYMBOL_HIDDEN);
            } else {
                UninitializeAllSymbols("Dome", "Connected");
            }
        }

        public void UpdateDeviceInfo(SafetyMonitorInfo deviceInfo) {
            AddOrUpdateSymbol("Safety", "Connected", deviceInfo.Connected);
            if (profileService.ActiveProfile.SafetyMonitorSettings.Id != "No_Device") {
                AddOrUpdateSymbol("Safety", "IsSafe", deviceInfo.Connected ? deviceInfo.IsSafe : null);
            } else {
                AddOrUpdateSymbol("Safety", "IsSafe", null);
            }
        }

        public void UpdateDeviceInfo(CameraInfo deviceInfo) {
            AddOrUpdateSymbol("Camera", "Connected", deviceInfo.Connected);
            if (deviceInfo.Connected) {
                AddOrUpdateSymbol("Camera", "Temperature", deviceInfo.Temperature);
                AddOrUpdateSymbol("Camera", "TemperatureSetPoint", deviceInfo.TemperatureSetPoint);
                AddOrUpdateSymbol("Camera", "CoolerOn", deviceInfo.CoolerOn);
                AddOrUpdateSymbol("Camera", "CoolerPower", deviceInfo.CoolerPower);

                // Hidden
                AddOrUpdateSymbol("Camera", "PixelSize", deviceInfo.PixelSize, SymbolType.SYMBOL_HIDDEN);
                AddOrUpdateSymbol("Camera", "XSize", deviceInfo.XSize, SymbolType.SYMBOL_HIDDEN);
                AddOrUpdateSymbol("Camera", "YSize", deviceInfo.YSize, SymbolType.SYMBOL_HIDDEN);
            } else {
                UninitializeAllSymbols("Camera", "Connected");
            }
        }

        public void UpdateDeviceInfo(FlatDeviceInfo deviceInfo) {
            AddOrUpdateSymbol("FlatPanel", "Connected", deviceInfo.Connected);
            if (deviceInfo.Connected) {
                AddOrUpdateSymbol("FlatPanel", "LightOn", deviceInfo.LightOn);
                AddOrUpdateSymbol("FlatPanel", "Brightness", deviceInfo.Brightness);
                AddOrUpdateSymbol("FlatPanel", "CoverState", (int)deviceInfo.CoverState, CoverConstants);
            } else {
                UninitializeAllSymbols("FlatPanel", "Connected");
            }
        }

        public void UpdateDeviceInfo(RotatorInfo deviceInfo) {
            AddOrUpdateSymbol("Rotator", "Connected", deviceInfo.Connected);
            if (deviceInfo.Connected) {
                AddOrUpdateSymbol("Rotator", "Position", deviceInfo.Position);
                AddOrUpdateSymbol("Rotator", "MechanicalPosition", deviceInfo.MechanicalPosition);
            } else {
                UninitializeAllSymbols("Rotator", "Connected");
            }
        }

        public void UpdateEndAutoFocusRun(AutoFocusInfo info) {
        }

        public void UpdateUserFocused(FocuserInfo info) {
        }

        public void UpdateDeviceInfo(GuiderInfo deviceInfo) {
            AddOrUpdateSymbol("Guider", "Connected", deviceInfo.Connected);
            if (deviceInfo.Connected && deviceInfo.RMSError is not null) {
                AddOrUpdateSymbol("Guider", "RMSTotal", deviceInfo.RMSError.Total.Arcseconds);
                AddOrUpdateSymbol("Guider", "RMSRA", deviceInfo.RMSError.RA.Arcseconds);
                AddOrUpdateSymbol("Guider", "RMSDec", deviceInfo.RMSError.Dec.Arcseconds);
                AddOrUpdateSymbol("Guider", "PeakRA", deviceInfo.RMSError.PeakRA.Arcseconds);
                AddOrUpdateSymbol("Guider", "PeakDec", deviceInfo.RMSError.PeakDec.Arcseconds);
            } else {
                UninitializeAllSymbols("Guider", "Connected");
            }
        }
    }
}
