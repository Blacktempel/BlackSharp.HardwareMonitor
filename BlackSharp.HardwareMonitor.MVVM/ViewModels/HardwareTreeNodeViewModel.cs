// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.Core.Converters;
using BlackSharp.Core.Converters.Enums;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;
using TelemetryHardwareKind = BlackSharp.HardwareMonitoring.Contracts.Telemetry.HardwareKind;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Provides presentation state and commands for hardware tree node.
    /// </summary>
    public sealed class HardwareTreeNodeViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="HardwareTreeNodeViewModel"/> class.
        /// </summary>
        /// <param name="hardwareMonitorClient">The hardware monitor client used by the operation.</param>
        /// <param name="name">The human-readable name associated with the target object.</param>
        /// <param name="detail">The detail used by the operation.</param>
        /// <param name="temperatureUnit">The temperature unit to use for sensor-value presentation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="hardwareMonitorClient"/> is <see langword="null"/>.
        /// </exception>
        HardwareTreeNodeViewModel(
            IHardwareMonitorClient hardwareMonitorClient,
            string name,
            string detail,
            TemperatureUnit temperatureUnit)
        {
            _hardwareMonitorClient = hardwareMonitorClient ?? throw new ArgumentNullException(nameof(hardwareMonitorClient));

            _name            = name   ?? string.Empty;
            _detail          = detail ?? string.Empty;
            _temperatureUnit = NormalizeTemperatureUnit(temperatureUnit);

            ApplyManualFanDutyCommand         = new AsyncRelayCommand(ApplyManualFanDutyAsync        );
            RestoreAutomaticFanControlCommand = new AsyncRelayCommand(RestoreAutomaticFanControlAsync);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the number of hertz in one kilohertz.
        /// </summary>
        private const double HertzPerKilohertz = 1_000.0;

        /// <summary>
        /// Defines the number of hertz in one megahertz.
        /// </summary>
        private const double HertzPerMegahertz = 1_000_000.0;

        /// <summary>
        /// Stores the decimal byte count in one kilobyte.
        /// </summary>
        private static readonly double s_bytesPerKilobyte = (double)DataUnitConverter.ToByte(1m, DataUnit.KiloByte);

        /// <summary>
        /// Stores the decimal byte count in one megabyte.
        /// </summary>
        private static readonly double s_bytesPerMegabyte = (double)DataUnitConverter.ToByte(1m, DataUnit.MegaByte);

        /// <summary>
        /// Stores the decimal byte count in one gigabyte.
        /// </summary>
        private static readonly double s_bytesPerGigabyte = (double)DataUnitConverter.ToByte(1m, DataUnit.GigaByte);

        /// <summary>
        /// Stores the decimal byte count in one terabyte.
        /// </summary>
        private static readonly double s_bytesPerTerabyte = (double)DataUnitConverter.ToByte(1m, DataUnit.TeraByte);

        /// <summary>
        /// Identifies the charge-level sensor relative to a battery hardware ID.
        /// </summary>
        private const string                                      BatteryChargeIDSuffix = "/Sensor/ChargeLevel";

        /// <summary>
        /// Identifies the charge-level sensor relative to a UPS hardware ID.
        /// </summary>
        private const string                                      UPSChargeIDSuffix = "/Sensor/Level/ChargeLevel";

        /// <summary>
        /// Defines the upper bound of the critical charge range in percent.
        /// </summary>
        private const double                                      CriticalBatteryChargePercent = 10.0;

        /// <summary>
        /// Defines the upper bound of the low charge range in percent.
        /// </summary>
        private const double                                      LowBatteryChargePercent = 20.0;

        /// <summary>
        /// Contains the current valid charge sensor used by the hardware badge.
        /// </summary>
        private SensorModel                                       _batteryChargeSensor;

        /// <summary>
        /// Identifies the SMART health state relative to a drive ID.
        /// </summary>
        private const string                                      DriveHealthStatusIDSuffix = "/State/HealthStatus";

        /// <summary>
        /// Identifies the SMART health explanation relative to a drive ID.
        /// </summary>
        private const string                                      DriveHealthDetailsIDSuffix = "/State/HealthDetails";

        /// <summary>
        /// Identifies the reliability log comparison relative to a drive ID.
        /// </summary>
        private const string                                      DriveUsageValidationIDSuffix = "/State/UsageValidation";

        /// <summary>
        /// Identifies a reliability comparison with a discrepancy.
        /// </summary>
        private const string                                      DriveUsageDiscrepancy = "UsageValidationDiscrepancy";

        /// <summary>
        /// Contains the reported authenticity warning for this drive.
        /// </summary>
        private HardwareStateModel                                _driveAuthenticityDetails;

        /// <summary>
        /// Contains the reported usage discrepancy for this drive.
        /// </summary>
        private HardwareStateModel                                _driveUsageDetails;

        /// <summary>
        /// Contains the SMART health explanation reported by the service.
        /// </summary>
        private HardwareStateModel                                _driveHealthDetails;

        /// <summary>
        /// Contains the current severity of the drive health indicator.
        /// </summary>
        private DriveHealthStatus                                 _driveHealthStatus;

        private string                                            _driveHealthText = string.Empty;

        /// <summary>
        /// Stores the hardware monitor client state associated with this instance.
        /// </summary>
        private readonly IHardwareMonitorClient                   _hardwareMonitorClient;

        /// <summary>
        /// Stores the fan control state associated with this instance.
        /// </summary>
        private ControlModel                                      _fanControl;

        /// <summary>
        /// Stores the fan control hardware state associated with this instance.
        /// </summary>
        private HardwareModel                                     _fanControlHardware;

        /// <summary>
        /// Stores the hardware state associated with this instance.
        /// </summary>
        private HardwareModel                                     _hardware;

        /// <summary>
        /// Stores the known hardware nodes by ID entries used by this component.
        /// </summary>
        private Dictionary<string, HardwareTreeNodeViewModel>     _hardwareNodesByID;

        /// <summary>
        /// Stores the information state associated with this instance.
        /// </summary>
        private InformationModel                                  _information;

        /// <summary>
        /// Stores the information group category state associated with this instance.
        /// </summary>
        private string                                            _informationGroupCategory;

        /// <summary>
        /// Stores the known sensor group nodes by kind entries used by this component.
        /// </summary>
        private Dictionary<SensorKind, HardwareTreeNodeViewModel> _sensorGroupNodesByKind;

        /// <summary>
        /// Stores the known sensor nodes by ID entries used by this component.
        /// </summary>
        private Dictionary<string, HardwareTreeNodeViewModel>     _sensorNodesByID;

        /// <summary>
        /// Stores the sensor state associated with this instance.
        /// </summary>
        private SensorModel                                       _sensor;

        private bool                                              _hasConfiguredSensorWarningRule;
        private bool                                              _hasEnabledSensorWarningRule;
        private bool                                              _hasActiveAboveSensorWarning;
        private bool                                              _hasActiveBelowSensorWarning;
        private bool                                              _isFavoriteSensor;
        private bool                                              _isPinnedToOnScreenDisplay;

        /// <summary>
        /// Stores the hardware ID owning this sensor node.
        /// </summary>
        private string                                            _sensorHardwareID = string.Empty;

        /// <summary>
        /// Stores the sensor group kind state associated with this instance.
        /// </summary>
        private SensorKind?                                       _sensorGroupKind;

        /// <summary>
        /// Stores the state state associated with this instance.
        /// </summary>
        private HardwareStateModel                                _state;

        /// <summary>
        /// Synchronizes access to state shared by concurrent operations.
        /// </summary>
        private IReadOnlyList<ControlModel>                       _synchronizedControls;

        /// <summary>
        /// Synchronizes access to state shared by concurrent operations.
        /// </summary>
        private IReadOnlyList<InformationModel>                   _synchronizedInformation;

        /// <summary>
        /// Synchronizes access to state shared by concurrent operations.
        /// </summary>
        private IReadOnlyList<SensorModel>                        _synchronizedSensors;

        /// <summary>
        /// Synchronizes access to state shared by concurrent operations.
        /// </summary>
        private IReadOnlyList<HardwareStateModel>                 _synchronizedState;

        /// <summary>
        /// Contains the hardware kind used for the last SMART health refresh.
        /// </summary>
        private HardwareKind?                                     _synchronizedHardwareKind;

        /// <summary>
        /// Synchronizes access to state shared by concurrent operations.
        /// </summary>
        private IReadOnlyList<HardwareModel>                      _synchronizedSubHardware;

        /// <summary>
        /// Tracks changes to this node's displayed children that have not yet been reported by a refresh.
        /// </summary>
        private bool                                              _childrenChanged;

        private bool     _canSetAutomaticMode;
        private bool     _canSetManualDuty;

        /// <summary>
        /// Stores the control operation status state associated with this instance.
        /// </summary>
        private LocalizedMessage _controlOperationStatus;
        private string _controlSafetyNote = string.Empty;
        private string _detail;

        /// <summary>
        /// Stores the is fan control busy state associated with this instance.
        /// </summary>
        private bool     _isFanControlBusy;

        /// <summary>
        /// Stores the expansion state.
        /// </summary>
        private bool     _isExpanded;

        /// <summary>
        /// Stores the is fan control group state associated with this instance.
        /// </summary>
        private bool     _isFanControlGroup;

        /// <summary>
        /// Stores the is state group state associated with this instance.
        /// </summary>
        private bool     _isStateGroup;

        /// <summary>
        /// Stores the manual duty initialized state associated with this instance.
        /// </summary>
        private bool     _manualDutyInitialized;
        private decimal? _manualDutyPercent;
        private string   _name;

        /// <summary>
        /// Stores the temperature unit state associated with this instance.
        /// </summary>
        private TemperatureUnit _temperatureUnit;

        /// <summary>
        /// Stores the refresh required state associated with this instance.
        /// </summary>
        private bool     _refreshRequired = true;
        private bool     _supportsAutomaticMode;
        private bool     _supportsManualDuty;
        private string   _valueText              = string.Empty;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the children associated with this instance.
        /// </summary>
        public ObservableCollectionEx<HardwareTreeNodeViewModel> Children { get; } = new();

        /// <summary>
        /// Gets or sets whether the hardware-tree branch is expanded.
        /// </summary>
        public bool IsExpanded
        {
            get => _isExpanded;
            set => SetField(ref _isExpanded, value);
        }

        /// <summary>
        /// Gets the apply manual fan duty command.
        /// </summary>
        public IAsyncRelayCommand ApplyManualFanDutyCommand { get; }

        /// <summary>
        /// Gets the restore automatic fan control command.
        /// </summary>
        public IAsyncRelayCommand RestoreAutomaticFanControlCommand { get; }

        /// <summary>
        /// Gets or sets a value indicating whether set automatic mode can be performed.
        /// </summary>
        public bool CanSetAutomaticMode
        {
            get => _canSetAutomaticMode;
            private set => SetField(ref _canSetAutomaticMode, value);
        }

        /// <summary>
        /// Gets or sets a value indicating whether set manual duty can be performed.
        /// </summary>
        public bool CanSetManualDuty
        {
            get => _canSetManualDuty;
            private set => SetField(ref _canSetManualDuty, value);
        }

        /// <summary>
        /// Gets or sets the control safety note.
        /// </summary>
        public string ControlSafetyNote
        {
            get => _controlSafetyNote;
            private set => SetField(ref _controlSafetyNote, value);
        }

        /// <summary>
        /// Gets or sets the detail.
        /// </summary>
        public string Detail
        {
            get => _detail;
            private set => SetField(ref _detail, value);
        }

        /// <summary>
        /// Gets the hardware category represented by this node, or <see langword="null"/> for grouping and data nodes.
        /// </summary>
        public HardwareKind? HardwareKind => _hardware?.HardwareKind;

        /// <summary>
        /// Gets whether the hardware has a current charge percentage between zero and one hundred.
        /// </summary>
        public bool HasBatteryChargeStatus => _batteryChargeSensor != null;

        /// <summary>
        /// Gets whether the charge percentage is above twenty percent.
        /// </summary>
        public bool IsBatteryChargeGood => _batteryChargeSensor?.Value > LowBatteryChargePercent;

        /// <summary>
        /// Gets whether the charge percentage is above ten and at most twenty percent.
        /// </summary>
        public bool IsBatteryChargeWarning => _batteryChargeSensor?.Value is > CriticalBatteryChargePercent and <= LowBatteryChargePercent;

        /// <summary>
        /// Gets whether the charge percentage is at most ten percent.
        /// </summary>
        public bool IsBatteryChargeBad => _batteryChargeSensor?.Value <= CriticalBatteryChargePercent;

        /// <summary>
        /// Gets the charge percentage the current culture.
        /// </summary>
        public string BatteryChargeText => _batteryChargeSensor == null
            ? string.Empty
            : string.Create(Culture.GetCurrent(), $"{_batteryChargeSensor.Value:0.00} {_batteryChargeSensor.Unit}");

        /// <summary>
        /// Gets the reported charge-sensor name and its formatted percentage.
        /// </summary>
        public string BatteryChargeToolTip
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_batteryChargeSensor?.Name))
                {
                    return BatteryChargeText;
                }

                return _batteryChargeSensor.Name + ": " + BatteryChargeText;
            }
        }

        /// <summary>
        /// Gets whether the row displays a SMART health indicator.
        /// </summary>
        public bool HasDriveHealthStatus => _driveHealthStatus != DriveHealthStatus.None;

        /// <summary>
        /// Gets whether the drive health indicator represents good health.
        /// </summary>
        public bool IsDriveHealthGood => _driveHealthStatus == DriveHealthStatus.Good;

        /// <summary>
        /// Gets whether the drive health indicator represents caution or a warning.
        /// </summary>
        public bool IsDriveHealthWarning => _driveHealthStatus is DriveHealthStatus.Caution or DriveHealthStatus.Warning;

        /// <summary>
        /// Gets whether the drive health indicator represents a failed or failing condition.
        /// </summary>
        public bool IsDriveHealthBad => _driveHealthStatus == DriveHealthStatus.Bad;

        /// <summary>
        /// Gets the localized drive health label.
        /// </summary>
        public string DriveHealthText
        {
            get => _driveHealthText;
            private set => SetField(ref _driveHealthText, value);
        }

        /// <summary>
        /// Gets the full SMART explanation, or the health label if no explanation is available.
        /// </summary>
        public string DriveHealthToolTip => _driveHealthDetails?.Value ?? DriveHealthText;

        /// <summary>
        /// Gets the full explanation displayed by this SMART details row.
        /// </summary>
        public string DriveHealthDetailsText => _state?.StateID?.EndsWith(DriveHealthDetailsIDSuffix, StringComparison.Ordinal) == true
            ? _state.Value
            : null;

        /// <summary>
        /// Gets whether the drive has a reported usage discrepancy.
        /// </summary>
        public bool HasDriveUsageDiscrepancy => _driveUsageDetails != null;

        /// <summary>
        /// Gets the reported explanation for the drive's discrepancy badge.
        /// </summary>
        public string DriveUsageToolTip => _driveUsageDetails?.Value;

        /// <summary>
        /// Gets whether this row displays a reliability comparison banner.
        /// </summary>
        public bool IsDriveUsageBanner => _state?.StateID?.EndsWith(DriveUsageValidationIDSuffix, StringComparison.Ordinal) == true
            && _state.RawValue == DriveUsageDiscrepancy;

        /// <summary>
        /// Gets the explanation displayed by the storage warning banner.
        /// </summary>
        public string DriveBannerText => IsDriveAuthenticityBanner || IsDriveUsageBanner ? _state.Value : DriveHealthDetailsText;

        /// <summary>
        /// Gets whether the drive has a reported authenticity warning.
        /// </summary>
        public bool HasDriveAuthenticityWarning => _driveAuthenticityDetails != null;

        /// <summary>
        /// Gets the evidence reported for the drive's authenticity warning.
        /// </summary>
        public string DriveAuthenticityToolTip => _driveAuthenticityDetails?.Value;

        /// <summary>
        /// Gets whether this row displays an authenticity warning banner.
        /// </summary>
        public bool IsDriveAuthenticityBanner => _state?.StateID?.EndsWith(StorageAuthenticityStatusExtensions.StateIDSuffix, StringComparison.Ordinal) == true
            && IsAuthenticityWarningState(_state);

        /// <summary>
        /// Gets the row theme selector for a visible storage warning banner.
        /// </summary>
        public string DriveBannerKind
        {
            get
            {
                if (IsDriveAuthenticityBanner)
                {
                    return "Authenticity";
                }

                if (IsDriveUsageBanner)
                {
                    return "Usage";
                }

                return DriveHealthDetailsText != null ? "Health" : string.Empty;
            }
        }

        /// <summary>
        /// Gets a value indicating whether the fan control condition is present.
        /// </summary>
        public bool IsFanControl => _fanControl?.IsFanControl == true;

        /// <summary>
        /// Gets a value indicating whether the value text visible condition is present.
        /// </summary>
        public bool IsValueTextVisible => !IsFanControl;

        /// <summary>
        /// Gets whether this sensor has a live or SQLite-recorded history that can be displayed.
        /// </summary>
        public bool CanShowSensorHistory => _sensor != null
            && (_hardwareMonitorClient is not ImportedHardwareMonitorClient imported
             || imported.Capabilities.SupportsRecordedSensorHistory);

        /// <summary>
        /// Gets whether this live sensor can be pinned to the on-screen display.
        /// </summary>
        public bool CanPinOnScreenDisplay => _sensor != null
            && _hardwareMonitorClient is not ImportedHardwareMonitorClient;

        /// <summary>
        /// Gets whether the node identifies a sensor in a live connection.
        /// </summary>
        public bool CanFavoriteSensor => CanPinOnScreenDisplay
            && !string.IsNullOrWhiteSpace(SensorID)
            && !string.IsNullOrWhiteSpace(SensorHardwareID);

        /// <summary>
        /// Gets whether the node supports any sensor actions.
        /// </summary>
        public bool HasSensorActions => CanShowSensorHistory || CanShowSensorWarnings || CanPinOnScreenDisplay;

        /// <summary>
        /// Gets whether this sensor is marked as a favorite in its connection.
        /// </summary>
        public bool IsFavoriteSensor
        {
            get => _isFavoriteSensor;
            internal set
            {
                if (SetField(ref _isFavoriteSensor, value))
                {
                    OnPropertyChanged(nameof(FavoriteSensorActionText));
                    OnPropertyChanged(nameof(SensorActionsToolTip    ));
                }
            }
        }

        /// <summary>
        /// Gets the localized action for the current favorite state.
        /// </summary>
        public string FavoriteSensorActionText => IsFavoriteSensor
            ? LanguageResources.FavoriteSensorRemove
            : LanguageResources.FavoriteSensorAdd;

        /// <summary>
        /// Gets whether the sensor is saved in the on-screen display.
        /// </summary>
        public bool IsPinnedToOnScreenDisplay
        {
            get => _isPinnedToOnScreenDisplay;
            internal set
            {
                if (SetField(ref _isPinnedToOnScreenDisplay, value))
                {
                    OnPropertyChanged(nameof(OnScreenDisplaySensorActionText));
                    OnPropertyChanged(nameof(SensorActionsToolTip           ));
                }
            }
        }

        /// <summary>
        /// Gets the localized action for the current display pin state.
        /// </summary>
        public string OnScreenDisplaySensorActionText => IsPinnedToOnScreenDisplay
            ? LanguageResources.OnScreenDisplayRemoveSensorHeader
            : LanguageResources.OnScreenDisplayPinSensorHeader;

        /// <summary>
        /// Gets the localized sensor actions label and the states represented by its indicator dots.
        /// </summary>
        public string SensorActionsToolTip
        {
            get
            {
                var text = LanguageResources.SensorActionsHeader;

                if (HasActiveAboveSensorWarning)
                {
                    text += Environment.NewLine + LanguageResources.SensorWarningAboveStatus;
                }

                if (HasActiveBelowSensorWarning)
                {
                    text += Environment.NewLine + LanguageResources.SensorWarningBelowStatus;
                }

                if (HasConfiguredSensorWarningRule && !HasActiveSensorWarning)
                {
                    text += Environment.NewLine + LanguageResources.SensorStatusWarningConfigured;
                }

                if (IsPinnedToOnScreenDisplay)
                {
                    text += Environment.NewLine + LanguageResources.SensorStatusPinnedToOnScreenDisplay;
                }

                if (IsFavoriteSensor)
                {
                    text += Environment.NewLine + LanguageResources.SensorStatusFavorite;
                }

                return text;
            }
        }

        /// <summary>
        /// Gets the owning hardware identifier for a sensor node.
        /// </summary>
        public string SensorHardwareID => _sensorHardwareID;

        /// <summary>
        /// Gets the sensor identifier for a sensor node.
        /// </summary>
        public string SensorID => _sensor?.SensorID ?? string.Empty;

        /// <summary>
        /// Gets the latest raw sensor reading.
        /// </summary>
        public double? SensorRawValue => _sensor?.Value;

        /// <summary>
        /// Gets whether the service has a saved warning rule for this sensor.
        /// </summary>
        public bool HasConfiguredSensorWarningRule => _hasConfiguredSensorWarningRule;

        /// <summary>
        /// Gets whether the service has an enabled warning rule for this sensor.
        /// </summary>
        public bool HasEnabledSensorWarningRule => _hasEnabledSensorWarningRule;

        /// <summary>
        /// Gets whether this node or a descendant currently has an above-limit or below-limit warning.
        /// </summary>
        public bool HasActiveSensorWarning => HasActiveAboveSensorWarning || HasActiveBelowSensorWarning;

        /// <summary>
        /// Gets whether this node or a descendant has an active above-limit warning.
        /// </summary>
        public bool HasActiveAboveSensorWarning => _hasActiveAboveSensorWarning;

        /// <summary>
        /// Gets whether this node or a descendant has an active below-limit warning.
        /// </summary>
        public bool HasActiveBelowSensorWarning => _hasActiveBelowSensorWarning;

        /// <summary>
        /// Gets whether this live sensor supports service warning rules.
        /// </summary>
        public bool CanShowSensorWarnings =>
            _sensor != null && _hardwareMonitorClient is IHardwareMonitorSensorWarningClient;

        /// <summary>
        /// Gets the canonical unit supplied by the sensor data source.
        /// </summary>
        public string SensorUnit => _sensor?.Unit ?? string.Empty;

        /// <summary>
        /// Gets whether this sensor shows a retained reading marked as stale.
        /// </summary>
        public bool IsSensorStale => _sensor?.IsStale == true && _sensor.LastValidValue.HasValue;

        /// <summary>
        /// Gets the explanation shown for a stale sensor reading.
        /// </summary>
        public string StaleSensorToolTip => IsSensorStale
            ? HardwareMonitorTranslation.StaleSensorToolTip(_sensor.StaleAfterMissingValues)
            : string.Empty;

        /// <summary>
        /// Gets the unit shown on the history graph after presentation conversion.
        /// </summary>
        public string SensorHistoryUnit
        {
            get
            {
                if (_sensor == null)
                {
                    return string.Empty;
                }

                if (_sensor.SensorKind == SensorKind.Temperature)
                {
                    return ConvertTemperature(0, _sensor.Unit, _temperatureUnit).Unit;
                }

                if (_sensor.SensorKind == SensorKind.Clock
                 && string.Equals(_sensor.Unit, HardwareMonitorUnits.Hertz, StringComparison.OrdinalIgnoreCase))
                {
                    return HardwareMonitorUnits.Megahertz;
                }

                return _sensor.Unit;
            }
        }

        /// <summary>
        /// Gets or sets the manual duty percent.
        /// </summary>
        public decimal? ManualDutyPercent
        {
            get => _manualDutyPercent;
            set
            {
                decimal? clampedValue = value.HasValue
                    ? Math.Clamp(value.Value, 0m, 100m)
                    : null;

                SetField(ref _manualDutyPercent, clampedValue);
            }
        }

        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string Name
        {
            get => _name;
            private set => SetField(ref _name, value);
        }

        /// <summary>
        /// Gets or sets a value indicating whether this instance supports automatic mode.
        /// </summary>
        public bool SupportsAutomaticMode
        {
            get => _supportsAutomaticMode;
            private set => SetField(ref _supportsAutomaticMode, value);
        }

        /// <summary>
        /// Gets or sets a value indicating whether this instance supports manual duty.
        /// </summary>
        public bool SupportsManualDuty
        {
            get => _supportsManualDuty;
            private set => SetField(ref _supportsManualDuty, value);
        }

        /// <summary>
        /// Gets or sets the value text.
        /// </summary>
        public string ValueText
        {
            get => _valueText;
            private set => SetField(ref _valueText, value);
        }

        /// <summary>
        /// Gets the tree state key segment.
        /// </summary>
        public string TreeStateKeySegment => CreateTreeStateKeySegment();

        /// <summary>
        /// Gets a value indicating whether the SMBIOS hardware condition is present.
        /// </summary>
        public bool IsSMBIOSHardware => _hardware?.HardwareID.StartsWith("SMBIOS", StringComparison.OrdinalIgnoreCase) == true;

        /// <summary>
        /// Gets the hardware identifier.
        /// </summary>
        internal string HardwareID => _hardware?.HardwareID ?? string.Empty;

        #endregion

        #region Public

        /// <summary>
        /// Creates hardware node.
        /// </summary>
        /// <param name="hardware">The hardware used by the operation.</param>
        /// <param name="hardwareMonitorClient">The hardware monitor client used by the operation.</param>
        /// <param name="temperatureUnit">The temperature unit to use for sensor-value presentation.</param>
        /// <returns>A new hardware node instance.</returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="hardware"/> is <see langword="null"/>.
        /// </exception>
        public static HardwareTreeNodeViewModel CreateHardwareNode(
            HardwareModel hardware,
            IHardwareMonitorClient hardwareMonitorClient,
            TemperatureUnit temperatureUnit)
        {
            if (hardware == null)
            {
                throw new ArgumentNullException(nameof(hardware));
            }

            var node = new HardwareTreeNodeViewModel(
                hardwareMonitorClient,
                hardware.Name,
                GetHardwareDetail(hardware),
                temperatureUnit)
            {
                _hardware = hardware,
            };

            node.Refresh();

            return node;
        }

        /// <summary>
        /// Applies the requested temperature unit to this node and all descendants for display.
        /// </summary>
        /// <param name="temperatureUnit">The temperature unit to use for sensor-value presentation.</param>
        public void ApplyTemperatureUnit(TemperatureUnit temperatureUnit)
        {
            var normalized = NormalizeTemperatureUnit(temperatureUnit);

            _temperatureUnit = normalized;

            OnPropertyChanged(nameof(SensorHistoryUnit));

            if (_sensor != null)
            {
                ValueText = FormatSensorValue(_sensor, normalized);
            }

            foreach (var child in Children)
            {
                child.ApplyTemperatureUnit(normalized);
            }
        }

        /// <summary>
        /// Converts a raw historical value to the sensor's current presentation unit.
        /// </summary>
        /// <param name="value">The canonical raw sensor value.</param>
        /// <returns>The value displayed on the history graph.</returns>
        public double ConvertSensorHistoryValue(double value)
        {
            if (_sensor?.SensorKind == SensorKind.Temperature)
            {
                return ConvertTemperature(value, _sensor.Unit, _temperatureUnit).Value;
            }

            if (_sensor?.SensorKind == SensorKind.Clock
             && string.Equals(_sensor.Unit, HardwareMonitorUnits.Hertz, StringComparison.OrdinalIgnoreCase))
            {
                return value / HertzPerMegahertz;
            }

            return value;
        }

        /// <summary>
        /// Applies pending changes to this node and its descendants.
        /// </summary>
        public void Refresh() => RefreshTree();

        #endregion

        #region Internal

        /// <summary>
        /// Refreshes localized presentation text for this node and its existing descendants.
        /// </summary>
        internal void RefreshLocalization()
        {
            if (_hardware != null)
            {
                Detail = GetHardwareDetail(_hardware);

                RefreshDriveHealth();

                OnPropertyChanged(nameof(BatteryChargeText   ));
                OnPropertyChanged(nameof(BatteryChargeToolTip));
            }
            else if (_sensor != null)
            {
                ValueText = FormatSensorValue(_sensor, _temperatureUnit);

                OnPropertyChanged(nameof(FavoriteSensorActionText       ));
                OnPropertyChanged(nameof(OnScreenDisplaySensorActionText));
                OnPropertyChanged(nameof(SensorActionsToolTip           ));
                OnPropertyChanged(nameof(StaleSensorToolTip             ));
            }
            else if (_information != null)
            {
                ValueText = FormatInformationValue(_information);
            }
            else if (_state != null)
            {
                RefreshStateText();
            }
            else if (_fanControl != null)
            {
                RefreshFanControlNode();
            }
            else if (_sensorGroupKind.HasValue)
            {
                Name = HardwareMonitorTranslation.GetSensorGroupName(_sensorGroupKind.Value);
            }
            else if (_informationGroupCategory != null)
            {
                Name = HardwareMonitorTranslation.GetInformationGroupName(_informationGroupCategory);
            }
            else if (_isFanControlGroup)
            {
                Name = LanguageResources.FanControlsGroupName;
            }
            else if (_isStateGroup)
            {
                Name = LanguageResources.HardwareStateGroupName;
            }

            // Update presentation text on each child in the existing tree.
            foreach (var child in Children)
            {
                child.RefreshLocalization();
            }
        }

        /// <summary>
        /// Finds a sensor in this hardware node or its nested hardware.
        /// </summary>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <returns>The matching sensor node, or <see langword="null"/>.</returns>
        internal HardwareTreeNodeViewModel FindSensorNode(string hardwareID, string sensorID)
        {
            if (string.Equals(HardwareID, hardwareID, StringComparison.OrdinalIgnoreCase))
            {
                if (_sensorGroupNodesByKind != null)
                {
                    // Look up the sensor identifier in each group of the matching device.
                    foreach (var group in _sensorGroupNodesByKind.Values)
                    {
                        if (group._sensorNodesByID?.TryGetValue(sensorID, out var sensor) == true)
                        {
                            return sensor;
                        }
                    }
                }

                return null;
            }

            if (_hardwareNodesByID != null)
            {
                // Search the nested hardware nodes for the owning device and sensor.
                foreach (var child in _hardwareNodesByID.Values)
                {
                    if (child.FindSensorNode(hardwareID, sensorID) is { } sensor)
                    {
                        return sensor;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Formats a sensor's current or last valid reading.
        /// </summary>
        /// <param name="sensor">The sensor to format.</param>
        /// <param name="temperatureUnit">The temperature unit to use for sensor-value presentation.</param>
        /// <returns>The formatted sensor value text.</returns>
        internal static string FormatSensorValue(SensorModel sensor, TemperatureUnit temperatureUnit)
        {
            var displayValue = sensor.Value ?? sensor.LastValidValue;

            if (!displayValue.HasValue)
            {
                return LanguageResources.NoSensorValue;
            }

            var value = displayValue.Value;
            var unit  = sensor.Unit;

            if (sensor.SensorKind == SensorKind.Temperature)
            {
                // Telemetry remains in its canonical source unit. Only the presentation value and label are converted.
                (value, unit) = ConvertTemperature(value, unit, temperatureUnit);
            }
            else if (sensor.SensorKind == SensorKind.Clock
                  && string.Equals(unit, HardwareMonitorUnits.Hertz, StringComparison.OrdinalIgnoreCase))
            {
                var magnitude = Math.Abs(value);

                if (magnitude >= HertzPerMegahertz)
                {
                    value /= HertzPerMegahertz;
                    unit   = HardwareMonitorUnits.Megahertz;
                }
                else if (magnitude >= HertzPerKilohertz)
                {
                    value /= HertzPerKilohertz;
                    unit   = HardwareMonitorUnits.Kilohertz;
                }
            }
            else if ((sensor.SensorKind == SensorKind.Data || sensor.SensorKind == SensorKind.Capacity)
                  && string.Equals(unit, HardwareMonitorUnits.Bytes, StringComparison.OrdinalIgnoreCase))
            {
                return FormatByteValue(value, false);
            }
            else if (sensor.SensorKind == SensorKind.Throughput
                  && string.Equals(unit, HardwareMonitorUnits.BytesPerSecond, StringComparison.OrdinalIgnoreCase))
            {
                return FormatByteValue(value, true);
            }

            var valueText = value.ToString(GetSensorValueFormat(sensor.SensorKind), Culture.GetCurrent());

            return string.IsNullOrWhiteSpace(unit)
                 ? valueText
                 : $"{valueText} {unit}";
        }

        /// <summary>
        /// Applies pending changes to this node and its descendants.
        /// </summary>
        /// <returns>Whether a displayed child collection changed in the refreshed subtree.</returns>
        internal bool RefreshTree()
        {
            if (!_refreshRequired)
            {
                return false;
            }

            _refreshRequired = false;

            bool informationChanged = false;
            bool controlsChanged    = false;
            bool sensorsChanged     = false;
            bool stateChanged       = false;
            bool subHardwareChanged = false;

            // Capture which portions changed so child collections are rebuilt only when their backing snapshots differ.
            if (_hardware != null)
            {
                Name      = _hardware.Name ?? string.Empty;
                Detail    = GetHardwareDetail(_hardware);
                ValueText = string.Empty;

                RefreshBatteryCharge();

                informationChanged = !ReferenceEquals(_synchronizedInformation, _hardware.Information);
                stateChanged       = _synchronizedHardwareKind != _hardware.HardwareKind
                                  || !ReferenceEquals(_synchronizedState      , _hardware.State      );
                sensorsChanged     = !ReferenceEquals(_synchronizedSensors    , _hardware.Sensors    )
                                  && !TryRefreshSensorValues(_hardware.Sensors);
                controlsChanged    = !ReferenceEquals(_synchronizedControls   , _hardware.Controls   );
                subHardwareChanged = !ReferenceEquals(_synchronizedSubHardware, _hardware.SubHardware);

                if (stateChanged)
                {
                    RefreshDriveHealth();
                    RefreshDriveUsageValidation();
                    RefreshDriveAuthenticity();
                    _synchronizedHardwareKind = _hardware.HardwareKind;
                }

                if (informationChanged || stateChanged || sensorsChanged || controlsChanged || subHardwareChanged)
                {
                    SynchronizeHardwareChildren(
                        informationChanged,
                        stateChanged,
                        sensorsChanged,
                        controlsChanged,
                        subHardwareChanged);
                }

                _synchronizedInformation = _hardware.Information;
                _synchronizedState       = _hardware.State;
                _synchronizedSensors     = _hardware.Sensors;
                _synchronizedControls    = _hardware.Controls;
                _synchronizedSubHardware = _hardware.SubHardware;

                if (!informationChanged && !stateChanged && !sensorsChanged && !controlsChanged && !subHardwareChanged)
                {
                    return false;
                }
            }
            else if (_sensor != null)
            {
                Name      = _sensor.Name ?? string.Empty;
                Detail    = _sensor.SensorKind.ToString();
                ValueText = FormatSensorValue(_sensor, _temperatureUnit);
            }
            else if (_information != null)
            {
                Name      = _information.Name ?? string.Empty;
                Detail    = _information.InformationKind.ToString();
                ValueText = FormatInformationValue(_information);

                SynchronizeInformationChildren();
            }
            else if (_state != null)
            {
                RefreshStateText();

                OnPropertyChanged(nameof(DriveHealthDetailsText   ));
                OnPropertyChanged(nameof(IsDriveUsageBanner       ));
                OnPropertyChanged(nameof(DriveBannerText          ));
                OnPropertyChanged(nameof(DriveBannerKind          ));
                OnPropertyChanged(nameof(IsDriveAuthenticityBanner));

                SynchronizeStateChildren();
            }
            else if (_fanControl != null)
            {
                RefreshFanControlNode();
            }

            bool structureChanged = _childrenChanged;
            _childrenChanged = false;

            // Refresh dirty descendants and collect their child collection changes.
            for (int index = 0; index < Children.Count; index++)
            {
                var child = Children[index];

                if (_hardware != null
                 && !informationChanged
                 && child._informationGroupCategory != null)
                {
                    continue;
                }

                if (_hardware != null
                 && !stateChanged
                 && child._isStateGroup)
                {
                    continue;
                }

                structureChanged |= child.RefreshTree();
            }

            return structureChanged;
        }

        /// <summary>
        /// Updates warning indicators for this node and its descendants.
        /// </summary>
        /// <param name="rules">The service-owned warning rules.</param>
        /// <param name="activeRuleIDs">Identifiers of active service warnings.</param>
        internal void ApplySensorWarningState(
            IReadOnlyList<SensorWarningRule> rules,
            IReadOnlySet<string> activeRuleIDs)
        {
            bool hasConfiguredRule = false;
            bool hasEnabledRule    = false;
            bool hasAbove          = false;
            bool hasBelow          = false;

            if (_sensor != null)
            {
                // Match rules for this sensor and classify active thresholds by direction.
                foreach (var rule in rules)
                {
                    if (!string.Equals(rule.HardwareID, _sensorHardwareID, StringComparison.OrdinalIgnoreCase)
                     || !string.Equals(rule.SensorID  , _sensor.SensorID , StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    hasConfiguredRule = true;
                    hasEnabledRule   |= rule.IsEnabled;

                    if (activeRuleIDs.Contains(rule.ID))
                    {
                        hasAbove |= rule.Comparison == SensorWarningComparison.Above;
                        hasBelow |= rule.Comparison == SensorWarningComparison.Below;
                    }
                }
            }

            if (_hasEnabledSensorWarningRule != hasEnabledRule)
            {
                _hasEnabledSensorWarningRule = hasEnabledRule;
                OnPropertyChanged(nameof(HasEnabledSensorWarningRule));
            }

            // Collect active directions from descendants after updating their own rule state.
            foreach (var child in Children)
            {
                child.ApplySensorWarningState(rules, activeRuleIDs);
                hasAbove |= child.HasActiveAboveSensorWarning;
                hasBelow |= child.HasActiveBelowSensorWarning;
            }

            bool configuredChanged = _hasConfiguredSensorWarningRule != hasConfiguredRule;
            bool aboveChanged      = _hasActiveAboveSensorWarning    != hasAbove;
            bool belowChanged      = _hasActiveBelowSensorWarning    != hasBelow;
            bool activeChanged     = HasActiveSensorWarning          != (hasAbove || hasBelow);

            _hasConfiguredSensorWarningRule = hasConfiguredRule;
            _hasActiveAboveSensorWarning    = hasAbove;
            _hasActiveBelowSensorWarning    = hasBelow;

            if (configuredChanged)
            {
                OnPropertyChanged(nameof(HasConfiguredSensorWarningRule));
            }

            if (aboveChanged)
            {
                OnPropertyChanged(nameof(HasActiveAboveSensorWarning));
            }

            if (belowChanged)
            {
                OnPropertyChanged(nameof(HasActiveBelowSensorWarning));
            }

            if (activeChanged)
            {
                OnPropertyChanged(nameof(HasActiveSensorWarning));
            }

            if (_sensor != null && (configuredChanged || aboveChanged || belowChanged))
            {
                OnPropertyChanged(nameof(SensorActionsToolTip));
            }
        }

        /// <summary>
        /// Updates hardware.
        /// </summary>
        /// <param name="value">The value to use for update hardware.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="value"/> is <see langword="null"/>.
        /// </exception>
        internal bool UpdateHardware(HardwareModel value)
        {
            value = value ?? throw new ArgumentNullException(nameof(value));

            // Protocol mapping reuses unchanged models, making reference equality a cheap no-op refresh check.
            if (ReferenceEquals(_hardware, value))
            {
                return false;
            }

            var hardwareKindChanged = _hardware?.HardwareKind != value.HardwareKind;

            _hardware = value;
            _refreshRequired = true;

            // Reset mutually exclusive node roles before this instance is synchronized as hardware.
            _information              = null;
            _informationGroupCategory = null;
            _state                    = null;
            _sensor                   = null;
            _fanControl               = null;
            _fanControlHardware       = null;
            _sensorGroupKind          = null;
            _isFanControlGroup        = false;
            _isStateGroup             = false;

            if (hardwareKindChanged)
            {
                OnPropertyChanged(nameof(HardwareKind));
            }

            return true;
        }

        #endregion

        #region Private

        /// <summary>
        /// Formats a state row's title, detail and value from its model.
        /// </summary>
        private void RefreshStateText()
        {
            var banner = DriveBannerText;

            if (IsDriveAuthenticityBanner)
            {
                Name = LanguageResources.DriveAuthenticityWarning;
            }
            else if (IsDriveUsageBanner)
            {
                Name = LanguageResources.DriveUsageDiscrepancy;
            }
            else if (banner != null)
            {
                Name = LanguageResources.DriveHealthDetails;
            }
            else
            {
                Name = _state.Name ?? string.Empty;
            }

            Detail    = banner ?? _state.StateKind.ToString();
            ValueText = banner == null ? FormatStateValue(_state) : string.Empty;
        }

        /// <summary>
        /// Finds a current percentage reading for the battery or UPS charge sensor.
        /// </summary>
        /// <param name="hardware">The hardware model whose direct sensors are inspected.</param>
        /// <returns>The valid charge sensor, or <see langword="null"/> when unavailable or stale.</returns>
        private static SensorModel FindBatteryChargeSensor(HardwareModel hardware)
        {
            string suffix;

            switch (hardware.HardwareKind)
            {
                case TelemetryHardwareKind.Battery:
                    suffix = BatteryChargeIDSuffix;
                    break;
                case TelemetryHardwareKind.UPS:
                    suffix = UPSChargeIDSuffix;
                    break;
                default:
                    return null;
            }

            var chargeID = hardware.HardwareID + suffix;

            return hardware.Sensors?.FirstOrDefault(sensor =>
                sensor != null
             && sensor.SensorKind == SensorKind.Level
             && string.Equals(sensor.SensorID, chargeID, StringComparison.OrdinalIgnoreCase)
             && string.Equals(sensor.Unit, "%", StringComparison.Ordinal)
             && !sensor.IsStale
             && sensor.Value is >= 0.0 and <= 100.0);
        }

        /// <summary>
        /// Updates the charge badge from the current hardware sensors and raises changed property notifications.
        /// </summary>
        private void RefreshBatteryCharge()
        {
            var previous = _batteryChargeSensor;

            _batteryChargeSensor = FindBatteryChargeSensor(_hardware);

            if (previous?.Value != _batteryChargeSensor?.Value)
            {
                OnPropertyChanged(nameof(HasBatteryChargeStatus));
                OnPropertyChanged(nameof(IsBatteryChargeGood   ));
                OnPropertyChanged(nameof(IsBatteryChargeWarning));
                OnPropertyChanged(nameof(IsBatteryChargeBad    ));
                OnPropertyChanged(nameof(BatteryChargeText     ));
                OnPropertyChanged(nameof(BatteryChargeToolTip  ));
            }
            else if (!string.Equals(previous?.Name, _batteryChargeSensor?.Name, StringComparison.Ordinal))
            {
                OnPropertyChanged(nameof(BatteryChargeToolTip));
            }
        }

        /// <summary>
        /// Finds the SMART health state in a storage model.
        /// </summary>
        /// <param name="hardware">The model to inspect.</param>
        /// <returns>The drive SMART health state, if present.</returns>
        private static HardwareStateModel FindDriveHealthState(HardwareModel hardware)
        {
            if (hardware.HardwareKind != TelemetryHardwareKind.Storage)
            {
                return null;
            }

            var statusID = hardware.HardwareID + DriveHealthStatusIDSuffix;

            return hardware.State?.FirstOrDefault(state => string.Equals(state?.StateID, statusID, StringComparison.Ordinal));
        }

        /// <summary>
        /// Reads the invariant SMART status and the reported explanation from the current hardware model.
        /// </summary>
        private void RefreshDriveHealth()
        {
            var health = FindDriveHealthState(_hardware);

            if (health == null)
            {
                SetDriveHealth(DriveHealthStatus.None, string.Empty, null);
                return;
            }

            var detailsID = _hardware.HardwareID + DriveHealthDetailsIDSuffix;
            var details   = _hardware.State.FirstOrDefault(state => string.Equals(state?.StateID, detailsID, StringComparison.Ordinal));

            switch (health.RawValue)
            {
                case nameof(DriveHealthStatus.Good):
                    SetDriveHealth(DriveHealthStatus.Good, LanguageResources.DriveHealthGood, details);
                    break;
                case nameof(DriveHealthStatus.Caution):
                    SetDriveHealth(DriveHealthStatus.Caution, LanguageResources.DriveHealthCaution, details);
                    break;
                case nameof(DriveHealthStatus.Warning):
                    SetDriveHealth(DriveHealthStatus.Warning, LanguageResources.DriveHealthWarning, details);
                    break;
                case nameof(DriveHealthStatus.Bad):
                    SetDriveHealth(DriveHealthStatus.Bad, LanguageResources.DriveHealthBad, details);
                    break;
                default:
                    SetDriveHealth(DriveHealthStatus.Unavailable, LanguageResources.DriveHealthUnavailable, details);
                    break;
            }
        }

        /// <summary>
        /// Reads the usage discrepancy independently of the SMART health state.
        /// </summary>
        private void RefreshDriveUsageValidation()
        {
            bool wasVisible = HasDriveUsageDiscrepancy;
            var previousToolTip = DriveUsageToolTip;

            var stateID = _hardware.HardwareID + DriveUsageValidationIDSuffix;

            _driveUsageDetails = _hardware.HardwareKind == TelemetryHardwareKind.Storage
                ? _hardware.State?.FirstOrDefault(state => state != null && state.StateID == stateID && state.RawValue == DriveUsageDiscrepancy)
                : null;

            if (wasVisible != HasDriveUsageDiscrepancy)
            {
                OnPropertyChanged(nameof(HasDriveUsageDiscrepancy));
            }

            if (!string.Equals(previousToolTip, DriveUsageToolTip, StringComparison.Ordinal))
            {
                OnPropertyChanged(nameof(DriveUsageToolTip));
            }
        }

        /// <summary>
        /// Checks whether the telemetry state contains a recognized authenticity warning.
        /// </summary>
        /// <param name="state">The drive authenticity state.</param>
        /// <returns>Whether the decoded status represents an authenticity warning.</returns>
        private static bool IsAuthenticityWarningState(HardwareStateModel state)
        {
            return StorageAuthenticityStatusExtensions.TryParseRawValue(state.RawValue, out var status) && status.IsWarning();
        }

        /// <summary>
        /// Reads the drive authenticity warning from the current hardware state.
        /// </summary>
        private void RefreshDriveAuthenticity()
        {
            var wasVisible      = HasDriveAuthenticityWarning;
            var previousToolTip = DriveAuthenticityToolTip;
            var stateID         = _hardware.HardwareID + StorageAuthenticityStatusExtensions.StateIDSuffix;

            _driveAuthenticityDetails = _hardware.HardwareKind == TelemetryHardwareKind.Storage
                ? _hardware.State?.FirstOrDefault(state => state != null && state.StateID == stateID && IsAuthenticityWarningState(state))
                : null;

            if (wasVisible != HasDriveAuthenticityWarning)
            {
                OnPropertyChanged(nameof(HasDriveAuthenticityWarning));
            }

            if (!string.Equals(previousToolTip, DriveAuthenticityToolTip, StringComparison.Ordinal))
            {
                OnPropertyChanged(nameof(DriveAuthenticityToolTip));
            }
        }

        /// <summary>
        /// Sets the drive health indicator.
        /// </summary>
        /// <param name="status">The indicator status.</param>
        /// <param name="text">The localized indicator label.</param>
        /// <param name="details">The reported SMART explanation, if available.</param>
        private void SetDriveHealth(DriveHealthStatus status, string text, HardwareStateModel details)
        {
            var previousToolTip = DriveHealthToolTip;

            _driveHealthDetails = details;
            DriveHealthText     = text;

            if (_driveHealthStatus != status)
            {
                _driveHealthStatus = status;

                OnPropertyChanged(nameof(HasDriveHealthStatus));
                OnPropertyChanged(nameof(IsDriveHealthGood   ));
                OnPropertyChanged(nameof(IsDriveHealthWarning));
                OnPropertyChanged(nameof(IsDriveHealthBad    ));
            }

            if (!string.Equals(previousToolTip, DriveHealthToolTip, StringComparison.Ordinal))
            {
                OnPropertyChanged(nameof(DriveHealthToolTip));
            }
        }

        /// <summary>
        /// Reconciles the displayed children with the desired order and tracks structural changes.
        /// </summary>
        /// <param name="desiredChildren">The children in display order.</param>
        private void ApplyChildren(IReadOnlyList<HardwareTreeNodeViewModel> desiredChildren)
        {
            var children = Children;

            // Reorder and reuse existing node instances so expansion, selection and control editor state survive updates.
            for (int index = 0; index < desiredChildren.Count; index++)
            {
                var desiredChild = desiredChildren[index];

                if (index < children.Count && ReferenceEquals(children[index], desiredChild))
                {
                    continue;
                }

                var existingIndex = children.IndexOf(desiredChild);

                if (existingIndex >= 0)
                {
                    children.Move(existingIndex, index);
                }
                else
                {
                    children.Insert(index, desiredChild);
                }

                _childrenChanged = true;
            }

            // Remove nodes beyond the last desired child.
            while (children.Count > desiredChildren.Count)
            {
                children.RemoveAt(children.Count - 1);
                _childrenChanged = true;
            }
        }

        /// <summary>
        /// Applies manual fan duty async.
        /// </summary>
        /// <returns>The value produced by apply manual fan duty async.</returns>
        private async Task ApplyManualFanDutyAsync()
        {
            // Update the backend first and reflect the requested duty in the view model only after the write succeeds.
            if (_fanControl == null
             || _fanControlHardware == null
             || !CanSetManualDuty
             || !ManualDutyPercent.HasValue
             || _isFanControlBusy)
            {
                return;
            }

            var dutyPercent = (int)Math.Round(ManualDutyPercent.Value);

            SetFanControlBusy(true);

            try
            {
                // Keep the node busy until the remote write completes so repeated UI commands cannot overlap.
                var result =
                    await _hardwareMonitorClient.TrySetManualFanDutyPercentAsync(
                        _fanControlHardware.HardwareID,
                        _fanControl.ControlID,
                        dutyPercent,
                        CancellationToken.None);

                _controlOperationStatus = result.IsSuccess
                    ? new LocalizedMessage(nameof(LanguageResources.ManualTargetFormat), dutyPercent)
                    : new LocalizedMessage(nameof(LanguageResources.ManualControlWriteFailed));
            }
            catch (Exception ex)
            {
                _controlOperationStatus = new LocalizedMessage(nameof(LanguageResources.ManualControlFailedFormat), ex.Message);
            }
            finally
            {
                SetFanControlBusy(false);

                RefreshFanControlNode();
            }
        }

        /// <summary>
        /// Normalizes a temperature unit supplied by persisted or UI state.
        /// </summary>
        /// <param name="temperatureUnit">The temperature unit to normalize.</param>
        /// <returns>A supported temperature unit.</returns>
        private static TemperatureUnit NormalizeTemperatureUnit(TemperatureUnit temperatureUnit)
        {
            return Enum.IsDefined(temperatureUnit)
                ? temperatureUnit
                : TemperatureUnit.Celsius;
        }

        /// <summary>
        /// Converts a temperature value from its source unit to the requested presentation unit.
        /// </summary>
        /// <param name="value">The source temperature value.</param>
        /// <param name="unit">The source temperature unit.</param>
        /// <param name="temperatureUnit">The requested presentation unit.</param>
        /// <returns>The converted temperature value and unit label.</returns>
        private static (double Value, string Unit) ConvertTemperature(
            double value,
            string unit,
            TemperatureUnit temperatureUnit)
        {
            var targetUnit = temperatureUnit switch
            {
                TemperatureUnit.Celsius    => HardwareMonitorUnits.Celsius,
                TemperatureUnit.Fahrenheit => HardwareMonitorUnits.Fahrenheit,
                TemperatureUnit.Kelvin     => HardwareMonitorUnits.Kelvin,
                _                          => unit,
            };

            if (string.Equals(unit, targetUnit, StringComparison.OrdinalIgnoreCase))
            {
                return (value, targetUnit);
            }

            var sourceValue = (float)value;
            float celsius;

            if (string.Equals(unit, HardwareMonitorUnits.Celsius, StringComparison.OrdinalIgnoreCase))
            {
                celsius = sourceValue;
            }
            else if (string.Equals(unit, HardwareMonitorUnits.Fahrenheit, StringComparison.OrdinalIgnoreCase))
            {
                celsius = TemperatureConverter.FahrenheitToCelsius(sourceValue);
            }
            else if (string.Equals(unit, HardwareMonitorUnits.Kelvin, StringComparison.OrdinalIgnoreCase))
            {
                celsius = TemperatureConverter.KelvinToCelsius(sourceValue);
            }
            else
            {
                return (value, unit);
            }

            return temperatureUnit switch
            {
                TemperatureUnit.Celsius    => (celsius, targetUnit),
                TemperatureUnit.Fahrenheit => (TemperatureConverter.CelsiusToFahrenheit(celsius), targetUnit),
                TemperatureUnit.Kelvin     => (TemperatureConverter.CelsiusToKelvin(celsius), targetUnit),
                _                          => (value, unit),
            };
        }

        /// <summary>
        /// Formats a byte amount or byte rate using a decimal prefix.
        /// </summary>
        /// <param name="value">The amount in bytes or the rate in bytes per second.</param>
        /// <param name="perSecond">Whether the value is a rate.</param>
        /// <returns>The scaled value and its unit.</returns>
        private static string FormatByteValue(double value, bool perSecond)
        {
            double divisor;
            string unit;

            var absoluteValue = Math.Abs(value);

            // Select the largest displayed decimal prefix that fits the magnitude.
            if (absoluteValue >= s_bytesPerTerabyte)
            {
                divisor = s_bytesPerTerabyte;
                unit    = HardwareMonitorUnits.Terabytes;
            }
            else if (absoluteValue >= s_bytesPerGigabyte)
            {
                divisor = s_bytesPerGigabyte;
                unit    = HardwareMonitorUnits.Gigabytes;
            }
            else if (absoluteValue >= s_bytesPerMegabyte)
            {
                divisor = s_bytesPerMegabyte;
                unit    = HardwareMonitorUnits.Megabytes;
            }
            else if (absoluteValue >= s_bytesPerKilobyte)
            {
                divisor = s_bytesPerKilobyte;
                unit    = HardwareMonitorUnits.Kilobytes;
            }
            else
            {
                divisor = 1.0;
                unit    = HardwareMonitorUnits.Bytes;
            }

            return string.Format(Culture.GetCurrent(), "{0:0.##} {1}{2}",
                value / divisor, unit, perSecond ? HardwareMonitorUnits.PerSecondSuffix : string.Empty);
        }

        /// <summary>
        /// Formats information value.
        /// </summary>
        /// <param name="information">The information used by the operation.</param>
        /// <returns>The formatted information value text.</returns>
        private static string FormatInformationValue(InformationModel information)
        {
            if (!string.IsNullOrWhiteSpace(information.Value))
            {
                return information.Value;
            }

            return string.IsNullOrWhiteSpace(information.RawValue)
                 ? LanguageResources.NoSensorValue
                 : information.RawValue;
        }

        /// <summary>
        /// Formats state value.
        /// </summary>
        /// <param name="state">The state used by the operation.</param>
        /// <returns>The formatted state value text.</returns>
        private static string FormatStateValue(HardwareStateModel state)
        {
            if (!string.IsNullOrWhiteSpace(state.Value))
            {
                return state.Value;
            }

            return string.IsNullOrWhiteSpace(state.RawValue)
                 ? LanguageResources.NoSensorValue
                 : state.RawValue;
        }

        /// <summary>
        /// Retrieves fan control ID.
        /// </summary>
        /// <returns>The requested fan control ID.</returns>
        private string GetFanControlID()
        {
            return _fanControl?.ControlID ?? string.Empty;
        }

        /// <summary>
        /// Formats the hardware kind and identity, omitting the manufacturer when the model starts with it.
        /// </summary>
        /// <param name="hardware">The hardware identity used for the detail text.</param>
        /// <returns>The localized hardware kind and the available manufacturer and model information.</returns>
        private static string GetHardwareDetail(HardwareModel hardware)
        {
            var manufacturer = hardware.Manufacturer?.Trim() ?? string.Empty;
            var model        = hardware.Model?.Trim() ?? string.Empty;
            var identity     = model;

            if (model.Length == 0)
            {
                identity = manufacturer;
            }
            // A manufacturer prefix inside a longer word does not identify the manufacturer.
            else if (manufacturer.Length > 0
                  && (!model.StartsWith(manufacturer, StringComparison.OrdinalIgnoreCase)
                   || (model.Length > manufacturer.Length && char.IsLetterOrDigit(model[manufacturer.Length]))))
            {
                identity = $"{manufacturer} {model}";
            }

            var hardwareKind = HardwareMonitorTranslation.GetHardwareKindName(hardware.HardwareKind);

            return identity.Length == 0 ? hardwareKind : $"{hardwareKind} - {identity}";
        }

        /// <summary>
        /// Creates an identity-based tree state segment with a display-name fallback.
        /// </summary>
        /// <param name="kind">The kind of tree node.</param>
        /// <param name="id">The stable identifier, when available.</param>
        /// <param name="type">The node's stable type.</param>
        /// <param name="displayName">The fallback name for nodes without an identifier.</param>
        /// <returns>A stable tree state key segment.</returns>
        private static string CreateTreeStateKeySegment(string kind, string id, string type, string displayName)
        {
            return string.IsNullOrWhiteSpace(id)
                 ? CreateTreeStateKeySegment(kind, new[] { id, type, displayName })
                 : CreateTreeStateKeySegment(kind, new[] { id, type });
        }

        /// <summary>
        /// Creates tree state key segment.
        /// </summary>
        /// <returns>A new tree state key segment instance.</returns>
        private string CreateTreeStateKeySegment()
        {
            // Display names are fallbacks only: a changing name must not invalidate a stable ID.
            if (_hardware != null)
            {
                return CreateTreeStateKeySegment(
                    "Hardware",
                    _hardware.HardwareID,
                    _hardware.HardwareKind.ToString(),
                    _hardware.Name);
            }

            if (_sensor != null)
            {
                return CreateTreeStateKeySegment("Sensor", _sensor.SensorID, _sensor.SensorKind.ToString(), _sensor.Name);
            }

            if (_information != null)
            {
                return CreateTreeStateKeySegment(
                    "Information",
                    _information.InformationID,
                    _information.InformationKind.ToString(),
                    _information.Name);
            }

            if (_state != null)
            {
                return CreateTreeStateKeySegment("State", _state.StateID, _state.StateKind.ToString(), _state.Name);
            }

            if (_fanControl != null)
            {
                // Fan-control IDs are only unique within their owning hardware device.
                return CreateTreeStateKeySegment(
                    "FanControl",
                    _fanControlHardware?.HardwareID,
                    _fanControl.ControlID,
                    _fanControl.Name);
            }

            if (_sensorGroupKind.HasValue)
            {
                return CreateTreeStateKeySegment("SensorGroup", _sensorGroupKind.Value.ToString());
            }

            if (_informationGroupCategory != null)
            {
                return CreateTreeStateKeySegment("InformationGroup", _informationGroupCategory);
            }

            if (_isStateGroup)
            {
                return CreateTreeStateKeySegment("HardwareState");
            }

            if (_isFanControlGroup)
            {
                return CreateTreeStateKeySegment("FanControls");
            }

            return CreateTreeStateKeySegment("Node", Name, Detail);
        }

        /// <summary>
        /// Creates tree state key segment.
        /// </summary>
        /// <param name="kind">The kind used by the operation.</param>
        /// <param name="values">The values used by the operation.</param>
        /// <returns>A new tree state key segment instance.</returns>
        private static string CreateTreeStateKeySegment(string kind, params string[] values)
        {
            return string.Join(
                "|",
                new[] { kind ?? string.Empty }
                    .Concat(values ?? Array.Empty<string>())
                    .Select(value => value ?? string.Empty));
        }

        /// <summary>
        /// Retrieves sensor ID.
        /// </summary>
        /// <returns>The requested sensor ID.</returns>
        private string GetSensorID()
        {
            return _sensor?.SensorID ?? string.Empty;
        }

        /// <summary>
        /// Retrieves information ID.
        /// </summary>
        /// <returns>The requested information ID.</returns>
        private string GetInformationID()
        {
            return _information?.InformationID ?? string.Empty;
        }

        /// <summary>
        /// Retrieves state ID.
        /// </summary>
        /// <returns>The requested state ID.</returns>
        private string GetStateID()
        {
            return _state?.StateID ?? string.Empty;
        }

        /// <summary>
        /// Retrieves sensor value format.
        /// </summary>
        /// <param name="sensorKind">The sensor kind used by the operation.</param>
        /// <returns>The requested sensor value format.</returns>
        private static string GetSensorValueFormat(SensorKind sensorKind)
        {
            switch (sensorKind)
            {
                case SensorKind.Voltage:
                    return "0.000";
                case SensorKind.Temperature:
                    return "0.00";
                default:
                    return "0.##";
            }
        }

        /// <summary>
        /// Refreshes fan control node.
        /// </summary>
        private void RefreshFanControlNode()
        {
            Name              = _fanControl.Name            ?? string.Empty;
            ControlSafetyNote = _fanControl.WriteSafetyNote ?? string.Empty;

            var details = new List<string>
            {
                HardwareMonitorTranslation.Mode(HardwareMonitorTranslation.FormatFanControlMode(_fanControl.CurrentMode)),
            };

            if (_fanControl.CurrentDutyPercent.HasValue)
            {
                details.Add(HardwareMonitorTranslation.CurrentDuty(_fanControl.CurrentDutyPercent.Value));
            }

            if (_controlOperationStatus != null)
            {
                details.Add(_controlOperationStatus.Text);
            }
            else if (_fanControl.CurrentMode == FanControlMode.ManualDuty && _fanControl.ManualDutyPercent.HasValue)
            {
                details.Add(HardwareMonitorTranslation.ManualTarget((int)Math.Round(_fanControl.ManualDutyPercent.Value)));
            }

            Detail    = string.Join(" - ", details);
            ValueText = string.Empty;

            // Seed the editor once; subsequent refreshes must not overwrite a value the user is currently adjusting.
            if (!_manualDutyInitialized)
            {
                var targetPercent = _fanControl.ManualDutyPercent ?? _fanControl.CurrentDutyPercent;

                ManualDutyPercent = targetPercent.HasValue
                    ? (decimal)Math.Round(targetPercent.Value)
                    : 50m;
                _manualDutyInitialized = true;
            }

            UpdateFanControlCapabilities();
        }

        /// <summary>
        /// Processes restore automatic fan control async for the hardware tree node component.
        /// </summary>
        /// <returns>The value produced by restore automatic fan control async.</returns>
        private async Task RestoreAutomaticFanControlAsync()
        {
            if (_fanControl == null
             || _fanControlHardware == null
             || !CanSetAutomaticMode
             || _isFanControlBusy)
            {
                return;
            }

            SetFanControlBusy(true);

            try
            {
                // The busy guard serializes automatic-mode restoration with manual duty commands.
                var result =
                    await _hardwareMonitorClient.TrySetAutomaticFanControlAsync(
                        _fanControlHardware.HardwareID,
                        _fanControl.ControlID,
                        CancellationToken.None);

                _controlOperationStatus = result.IsSuccess
                    ? new LocalizedMessage(nameof(LanguageResources.AutomaticControlRestored))
                    : new LocalizedMessage(nameof(LanguageResources.AutomaticControlWriteFailed));
            }
            catch (Exception ex)
            {
                _controlOperationStatus =
                    new LocalizedMessage(nameof(LanguageResources.AutomaticControlFailedFormat), ex.Message);
            }
            finally
            {
                SetFanControlBusy(false);

                RefreshFanControlNode();
            }
        }

        /// <summary>
        /// Updates fan control busy.
        /// </summary>
        /// <param name="value">The value to use for set fan control busy.</param>
        private void SetFanControlBusy(bool value)
        {
            _isFanControlBusy = value;

            UpdateFanControlCapabilities();
        }

        /// <summary>
        /// Processes synchronize fan control group for the hardware tree node component.
        /// </summary>
        /// <param name="hardware">The hardware used by the operation.</param>
        /// <param name="controls">The controls used by the operation.</param>
        private void SynchronizeFanControlGroup(HardwareModel hardware, IEnumerable<ControlModel> controls)
        {
            _refreshRequired          = true;
            _hardware                 = null;
            _information              = null;
            _informationGroupCategory = null;
            _state                    = null;
            _sensor                   = null;
            _fanControl               = null;
            _fanControlHardware       = hardware;
            _sensorGroupKind          = null;
            _isFanControlGroup        = true;
            _isStateGroup             = false;
            Name                      = LanguageResources.FanControlsGroupName;
            Detail                    = string.Empty;
            ValueText                 = string.Empty;

            var desiredChildren = new List<HardwareTreeNodeViewModel>();

            // Reuse controls by their stable protocol ID so sliders and pending UI state survive refreshes.
            var controlNodes = Children
                .Where(child => child._fanControl != null)
                .GroupBy(child => child.GetFanControlID(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            // Synchronize fan control nodes in a stable order to avoid unnecessary collection churn and preserve expansion state.
            foreach (var currentControl in controls.OrderBy(value => value.Name, StringComparer.OrdinalIgnoreCase))
            {
                controlNodes.TryGetValue(currentControl.ControlID ?? string.Empty, out var controlNode);

                if (controlNode == null)
                {
                    controlNode = new HardwareTreeNodeViewModel(
                        _hardwareMonitorClient,
                        currentControl.Name,
                        string.Empty,
                        _temperatureUnit);
                }

                controlNode.UpdateFanControl(hardware, currentControl);

                desiredChildren.Add(controlNode);
            }

            ApplyChildren(desiredChildren);
        }

        /// <summary>
        /// Processes synchronize hardware children for the hardware tree node component.
        /// </summary>
        /// <param name="informationChanged">The information changed used by the operation.</param>
        /// <param name="stateChanged">The state changed used by the operation.</param>
        /// <param name="sensorsChanged">The sensors changed used by the operation.</param>
        /// <param name="controlsChanged">The controls changed used by the operation.</param>
        /// <param name="subHardwareChanged">The sub hardware changed used by the operation.</param>
        private void SynchronizeHardwareChildren(
            bool informationChanged,
            bool stateChanged,
            bool sensorsChanged,
            bool controlsChanged,
            bool subHardwareChanged)
        {
            var desiredChildren = new List<HardwareTreeNodeViewModel>();

            // Reuse nodes by stable IDs to preserve expansion state and bindings across hardware refreshes.
            _hardwareNodesByID ??= Children
                .Where(child => child._hardware != null)
                .GroupBy(child => child.HardwareID, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            _sensorGroupNodesByKind ??= Children
                .Where(child => child._sensorGroupKind.HasValue)
                .GroupBy(child => child._sensorGroupKind.Value)
                .ToDictionary(group => group.Key, group => group.First());

            if (subHardwareChanged)
            {
                // Reconcile every current subhardware model with its existing tree node and grouping hierarchy.
                foreach (var subHardware in _hardware.SubHardware)
                {
                    var hardwareID = subHardware.HardwareID ?? string.Empty;

                    _hardwareNodesByID.TryGetValue(hardwareID, out var hardwareNode);

                    if (hardwareNode == null)
                    {
                        hardwareNode = CreateHardwareNode(subHardware, _hardwareMonitorClient, _temperatureUnit);
                        _hardwareNodesByID[hardwareID] = hardwareNode;
                    }
                    else
                    {
                        hardwareNode.UpdateHardware(subHardware);
                    }

                    desiredChildren.Add(hardwareNode);
                }

                if (_hardwareNodesByID.Count != _hardware.SubHardware.Count)
                {
                    _hardwareNodesByID.Clear();

                    foreach (var node in desiredChildren)
                    {
                        _hardwareNodesByID[node.HardwareID] = node;
                    }
                }
            }
            else
            {
                desiredChildren.AddRange(Children.FindAll(child => child._hardware != null));
            }

            if (_driveUsageDetails != null)
            {
                var details = Children.Find(child => child.IsDriveUsageBanner)
                           ?? new HardwareTreeNodeViewModel(_hardwareMonitorClient, string.Empty, string.Empty, _temperatureUnit);

                details.UpdateState(_driveUsageDetails);
                desiredChildren.Insert(0, details);
            }

            if (_driveHealthDetails != null)
            {
                var details = Children.Find(child => child.DriveHealthDetailsText != null)
                           ?? new HardwareTreeNodeViewModel(_hardwareMonitorClient, string.Empty, string.Empty, _temperatureUnit);

                details.UpdateState(_driveHealthDetails);
                desiredChildren.Insert(0, details);
            }

            if (_driveAuthenticityDetails != null)
            {
                var details = Children.Find(child => child.IsDriveAuthenticityBanner)
                           ?? new HardwareTreeNodeViewModel(_hardwareMonitorClient, string.Empty, string.Empty, _temperatureUnit);

                details.UpdateState(_driveAuthenticityDetails);
                desiredChildren.Insert(0, details);
            }

            if (informationChanged)
            {
                var informationGroupNodes = Children
                    .Where(child => child._informationGroupCategory != null)
                    .GroupBy(child => child._informationGroupCategory, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

                // Rebuild each information category from its ordered child nodes while reusing existing groups.
                foreach (var informationGroup in
                    (_hardware.Information ?? Array.Empty<InformationModel>())
                        .GroupBy(info => info.Category ?? string.Empty)
                        .OrderBy(group =>
                            HardwareMonitorTranslation.GetInformationGroupName(group.Key)))
                {
                    informationGroupNodes.TryGetValue(informationGroup.Key, out var groupNode);

                    if (groupNode == null)
                    {
                        groupNode = new HardwareTreeNodeViewModel(
                            _hardwareMonitorClient,
                            HardwareMonitorTranslation.GetInformationGroupName(informationGroup.Key),
                            string.Empty,
                            _temperatureUnit);
                    }

                    groupNode.SynchronizeInformationGroup(informationGroup.Key, informationGroup);

                    desiredChildren.Add(groupNode);
                }
            }
            else
            {
                desiredChildren.AddRange(Children.FindAll(child => child._informationGroupCategory != null));
            }

            var stateGroupNode = Children.Find(child => child._isStateGroup);

            if (stateChanged)
            {
                var state =
                    _hardware.State ?? Array.Empty<HardwareStateModel>();

                if (state.Count > 0)
                {
                    if (stateGroupNode == null)
                    {
                        stateGroupNode = new HardwareTreeNodeViewModel(
                            _hardwareMonitorClient,
                            LanguageResources.HardwareStateGroupName,
                            string.Empty,
                            _temperatureUnit);
                    }

                    if (_driveHealthDetails != null || _driveUsageDetails != null || _driveAuthenticityDetails != null)
                    {
                        stateGroupNode.SynchronizeStateGroup(state.Where(entry =>
                            !ReferenceEquals(entry, _driveHealthDetails      )
                         && !ReferenceEquals(entry, _driveUsageDetails       )
                         && !ReferenceEquals(entry, _driveAuthenticityDetails)));
                    }
                    else
                    {
                        stateGroupNode.SynchronizeStateGroup(state);
                    }

                    desiredChildren.Add(stateGroupNode);
                }
            }
            else if (stateGroupNode != null)
            {
                desiredChildren.Add(stateGroupNode);
            }

            if (sensorsChanged)
            {
                // Rebuild each sensor-type group and attach it to the proper state or hardware parent.
                foreach (var sensorGroup in _hardware.Sensors
                    .GroupBy(sensor => sensor.SensorKind)
                    .OrderBy(group => group.Key))
                {
                    _sensorGroupNodesByKind.TryGetValue(sensorGroup.Key, out var groupNode);

                    if (groupNode == null)
                    {
                        groupNode = new HardwareTreeNodeViewModel(
                            _hardwareMonitorClient,
                            HardwareMonitorTranslation.GetSensorGroupName(sensorGroup.Key),
                            string.Empty,
                            _temperatureUnit);

                        _sensorGroupNodesByKind[sensorGroup.Key] = groupNode;
                    }

                    groupNode.SynchronizeSensorGroup(_hardware.HardwareID, sensorGroup.Key, sensorGroup);

                    desiredChildren.Add(groupNode);
                }

                if (_sensorGroupNodesByKind.Count != desiredChildren.Count(child => child._sensorGroupKind.HasValue))
                {
                    _sensorGroupNodesByKind.Clear();

                    foreach (var node in desiredChildren.Where(child => child._sensorGroupKind.HasValue))
                    {
                        _sensorGroupNodesByKind[node._sensorGroupKind.Value] = node;
                    }
                }
            }
            else
            {
                desiredChildren.AddRange(Children.FindAll(child => child._sensorGroupKind.HasValue));
            }

            if (controlsChanged)
            {
                var fanControls = _hardware.Controls
                    .Where(control => control.IsFanControl)
                    .ToList();

                if (fanControls.Count > 0)
                {
                    var controlGroupNode = Children.Find(child => child._isFanControlGroup);

                    if (controlGroupNode == null)
                    {
                        controlGroupNode = new HardwareTreeNodeViewModel(
                            _hardwareMonitorClient,
                            LanguageResources.FanControlsGroupName,
                            string.Empty,
                            _temperatureUnit);
                    }

                    controlGroupNode.SynchronizeFanControlGroup(_hardware, fanControls);

                    desiredChildren.Add(controlGroupNode);
                }
            }
            else
            {
                var controlGroupNode = Children.Find(child => child._isFanControlGroup);

                if (controlGroupNode != null)
                {
                    desiredChildren.Add(controlGroupNode);
                }
            }

            ApplyChildren(desiredChildren);
        }

        /// <summary>
        /// Refreshes sensor values in place when their identifiers, names and groups still match.
        /// </summary>
        /// <param name="sensors">The latest sensor models for this hardware.</param>
        /// <returns>Whether the existing groups and sensor nodes could be reused without reconciliation.</returns>
        private bool TryRefreshSensorValues(IReadOnlyList<SensorModel> sensors)
        {
            if (_synchronizedSensors == null || _sensorGroupNodesByKind == null || sensors.Count != _synchronizedSensors.Count)
            {
                return false;
            }

            // Check the sensor layout before updating any values in the existing tree.
            for (int index = 0; index < sensors.Count; ++index)
            {
                var current  = sensors[index];
                var previous = _synchronizedSensors[index];

                if (!ReferenceEquals(current, previous)
                 && (current.SensorKind != previous.SensorKind
                  || !StringComparer.OrdinalIgnoreCase.Equals(current.SensorID, previous.SensorID)
                  || !StringComparer.Ordinal.Equals(current.Name, previous.Name)))
                {
                    return false;
                }
            }

            // Rebind only the sensors with new models; their groups and positions stay unchanged.
            for (int index = 0; index < sensors.Count; ++index)
            {
                var sensor = sensors[index];

                if (ReferenceEquals(sensor, _synchronizedSensors[index]))
                {
                    continue;
                }

                var groupNode  = _sensorGroupNodesByKind[sensor.SensorKind];
                var sensorNode = groupNode._sensorNodesByID[sensor.SensorID ?? string.Empty];

                sensorNode.UpdateSensor(sensor);
                sensorNode.Refresh();
            }

            return true;
        }

        /// <summary>
        /// Processes synchronize sensor group for the hardware tree node component.
        /// </summary>
        /// <param name="hardwareID">The hardware that owns the sensors.</param>
        /// <param name="groupKind">The group kind used by the operation.</param>
        /// <param name="sensors">The sensors used by the operation.</param>
        private void SynchronizeSensorGroup(string hardwareID, SensorKind groupKind, IEnumerable<SensorModel> sensors)
        {
            _refreshRequired          = true;
            _hardware                 = null;
            _information              = null;
            _informationGroupCategory = null;
            _state                    = null;
            _sensor                   = null;
            _fanControl               = null;
            _fanControlHardware       = null;
            _sensorGroupKind          = groupKind;
            _sensorHardwareID         = hardwareID ?? string.Empty;

            // Rebind the group node in place, then reconcile sensor children by ID to preserve selection and expansion state.
            _isFanControlGroup        = false;
            _isStateGroup             = false;
            Name                      = HardwareMonitorTranslation.GetSensorGroupName(groupKind);
            Detail                    = string.Empty;
            ValueText                 = string.Empty;

            _sensorNodesByID ??= Children
                .Where(child => child._sensor != null)
                .GroupBy(child => child.GetSensorID(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            var sensorList = sensors as IReadOnlyCollection<SensorModel>
                ?? sensors.ToArray();

            var topologyChanged = sensorList.Count != _sensorNodesByID.Count
                               || sensorList.Any(sensor =>
                                   !_sensorNodesByID.TryGetValue(sensor.SensorID ?? string.Empty, out var node)
                                || !StringComparer.Ordinal.Equals(sensor.Name, node._sensor?.Name));

            if (!topologyChanged)
            {
                // Update the existing models while preserving each sensor's position.
                foreach (var currentSensor in sensorList)
                {
                    var node = _sensorNodesByID[currentSensor.SensorID ?? string.Empty];
                    node.UpdateSensor(currentSensor);
                    node._sensorHardwareID = _sensorHardwareID;
                }

                return;
            }

            var desiredChildren = new List<HardwareTreeNodeViewModel>(sensorList.Count);

            // Reconcile every current sensor with its established node in deterministic display order.
            foreach (var currentSensor in sensorList.OrderBy(value => value.Name, StringComparer.OrdinalIgnoreCase))
            {
                _sensorNodesByID.TryGetValue(currentSensor.SensorID ?? string.Empty, out var sensorNode);

                if (sensorNode == null)
                {
                    sensorNode = new HardwareTreeNodeViewModel(
                        _hardwareMonitorClient,
                        currentSensor.Name,
                        currentSensor.SensorKind.ToString(),
                        _temperatureUnit);
                }

                sensorNode.UpdateSensor(currentSensor);

                sensorNode._sensorHardwareID = _sensorHardwareID;

                desiredChildren.Add(sensorNode);
            }

            ApplyChildren(desiredChildren);

            _sensorNodesByID.Clear();

            foreach (var node in desiredChildren)
            {
                _sensorNodesByID[node.GetSensorID()] = node;
            }
        }

        /// <summary>
        /// Processes synchronize information group for the hardware tree node component.
        /// </summary>
        /// <param name="category">The category used by the operation.</param>
        /// <param name="information">The information used by the operation.</param>
        private void SynchronizeInformationGroup(string category, IEnumerable<InformationModel> information)
        {
            _refreshRequired          = true;
            _hardware                 = null;
            _information              = null;
            _informationGroupCategory = category ?? string.Empty;
            _state                    = null;
            _sensor                   = null;
            _fanControl               = null;
            _fanControlHardware       = null;
            _sensorGroupKind          = null;
            _isFanControlGroup        = false;
            _isStateGroup             = false;
            Name                      = HardwareMonitorTranslation.GetInformationGroupName(_informationGroupCategory);
            Detail                    = string.Empty;
            ValueText                 = string.Empty;

            var desiredChildren = new List<HardwareTreeNodeViewModel>();

            // Match by stable information ID rather than display name, which can change with localization.
            var informationNodes = Children
                .Where(child => child._information != null)
                .GroupBy(child => child.GetInformationID(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            // Reconcile every current information item with its established node in display order.
            foreach (var currentInformation in information.OrderBy(value => value.Name, StringComparer.OrdinalIgnoreCase))
            {
                informationNodes.TryGetValue(currentInformation.InformationID ?? string.Empty, out var informationNode);

                if (informationNode == null)
                {
                    informationNode = new HardwareTreeNodeViewModel(
                        _hardwareMonitorClient,
                        currentInformation.Name,
                        currentInformation.InformationKind.ToString(),
                        _temperatureUnit);
                }

                informationNode.UpdateInformation(currentInformation);

                desiredChildren.Add(informationNode);
            }

            ApplyChildren(desiredChildren);
        }

        /// <summary>
        /// Processes synchronize information children for the hardware tree node component.
        /// </summary>
        private void SynchronizeInformationChildren()
        {
            var informationChildren =
                _information?.Children ?? Array.Empty<InformationModel>();

            SynchronizeModelChildren(
                informationChildren,
                child => child._information != null,
                child => child.GetInformationID(),
                information => information.InformationID,
                information => information.Name,
                information => information.InformationKind.ToString(),
                (node, information) => node.UpdateInformation(information));
        }

        /// <summary>
        /// Processes synchronize state children for the hardware tree node component.
        /// </summary>
        private void SynchronizeStateChildren()
        {
            var stateChildren =
                _state?.Children ?? Array.Empty<HardwareStateModel>();

            SynchronizeModelChildren(
                stateChildren,
                child => child._state != null,
                child => child.GetStateID(),
                state => state.StateID,
                state => state.Name,
                state => state.StateKind.ToString(),
                (node, state) => node.UpdateState(state));
        }

        /// <summary>
        /// Processes synchronize model children for the hardware tree node component.
        /// </summary>
        /// <typeparam name="TModel">The model type.</typeparam>
        /// <param name="models">The models used by the operation.</param>
        /// <param name="isModelNode">The is model node used by the operation.</param>
        /// <param name="getNodeID">The get node identifier.</param>
        /// <param name="getModelID">The get model identifier.</param>
        /// <param name="getModelName">The get model name used by the operation.</param>
        /// <param name="getModelKind">The get model kind used by the operation.</param>
        /// <param name="updateNode">The update node used by the operation.</param>
        private void SynchronizeModelChildren<TModel>(
            IReadOnlyList<TModel> models,
            Func<HardwareTreeNodeViewModel, bool> isModelNode,
            Func<HardwareTreeNodeViewModel, string> getNodeID,
            Func<TModel, string> getModelID,
            Func<TModel, string> getModelName,
            Func<TModel, string> getModelKind,
            Action<HardwareTreeNodeViewModel, TModel> updateNode)
            where TModel : class
        {
            var desiredChildren = new List<HardwareTreeNodeViewModel>();

            var existingNodes = Children
                .Where(isModelNode)
                .GroupBy(getNodeID, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            // Match by stable model ID, update in place, then let ApplyChildren reconcile ordering and removals.
            foreach (var model in models)
            {
                if (model == null)
                {
                    continue;
                }

                existingNodes.TryGetValue(getModelID(model) ?? string.Empty, out var node);

                if (node == null)
                {
                    node = new HardwareTreeNodeViewModel(
                        _hardwareMonitorClient,
                        getModelName(model),
                        getModelKind(model),
                        _temperatureUnit);
                }

                updateNode(node, model);

                desiredChildren.Add(node);
            }

            ApplyChildren(desiredChildren);
        }

        /// <summary>
        /// Processes synchronize state group for the hardware tree node component.
        /// </summary>
        /// <param name="state">The state used by the operation.</param>
        private void SynchronizeStateGroup(IEnumerable<HardwareStateModel> state)
        {
            _refreshRequired          = true;
            _hardware                 = null;
            _information              = null;
            _informationGroupCategory = null;
            _state                    = null;
            _sensor                   = null;
            _fanControl               = null;
            _fanControlHardware       = null;
            _sensorGroupKind          = null;
            _isFanControlGroup        = false;
            _isStateGroup             = true;
            Name                      = LanguageResources.HardwareStateGroupName;
            Detail                    = string.Empty;
            ValueText                 = string.Empty;

            var desiredChildren = new List<HardwareTreeNodeViewModel>();

            // Reuse nodes by their protocol ID so bindings and expansion state survive a refresh.
            var stateNodes = Children
                .Where(child => child._state != null)
                .GroupBy(child => child.GetStateID(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            // Reconcile every current state item and its nested children with the existing tree nodes.
            foreach (var currentState in state.OrderBy(value => value.Name, StringComparer.OrdinalIgnoreCase))
            {
                stateNodes.TryGetValue(currentState.StateID ?? string.Empty, out var stateNode);

                if (stateNode == null)
                {
                    stateNode = new HardwareTreeNodeViewModel(
                        _hardwareMonitorClient,
                        currentState.Name,
                        currentState.StateKind.ToString(),
                        _temperatureUnit);
                }

                stateNode.UpdateState(currentState);

                desiredChildren.Add(stateNode);
            }

            ApplyChildren(desiredChildren);
        }

        /// <summary>
        /// Updates information.
        /// </summary>
        /// <param name="information">The information used by the operation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="information"/> is <see langword="null"/>.
        /// </exception>
        private void UpdateInformation(InformationModel information)
        {
            information = information ?? throw new ArgumentNullException(nameof(information));

            if (ReferenceEquals(_information, information))
            {
                return;
            }

            _hardware = null;

            _information     = information;
            _refreshRequired = true;

            _informationGroupCategory = null;
            _state                    = null;
            _sensor                   = null;
            _fanControl               = null;
            _fanControlHardware       = null;
            _sensorGroupKind          = null;
            _isFanControlGroup        = false;
            _isStateGroup             = false;
        }

        /// <summary>
        /// Updates state.
        /// </summary>
        /// <param name="state">The state used by the operation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="state"/> is <see langword="null"/>.
        /// </exception>
        private void UpdateState(HardwareStateModel state)
        {
            state = state ?? throw new ArgumentNullException(nameof(state));

            if (ReferenceEquals(_state, state))
            {
                return;
            }

            _hardware                 = null;
            _information              = null;
            _informationGroupCategory = null;

            _state           = state;
            _refreshRequired = true;

            _sensor             = null;
            _fanControl         = null;
            _fanControlHardware = null;
            _sensorGroupKind    = null;
            _isFanControlGroup  = false;
            _isStateGroup       = false;
        }

        /// <summary>
        /// Updates fan control.
        /// </summary>
        /// <param name="hardware">The hardware used by the operation.</param>
        /// <param name="fanControl">The fan control used by the operation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="hardware"/> is <see langword="null"/>.
        /// </exception>
        private void UpdateFanControl(HardwareModel hardware, ControlModel fanControl)
        {
            hardware   = hardware   ?? throw new ArgumentNullException(nameof(hardware  ));
            fanControl = fanControl ?? throw new ArgumentNullException(nameof(fanControl));

            if (ReferenceEquals(_fanControlHardware, hardware)
             && ReferenceEquals(_fanControl, fanControl))
            {
                return;
            }

            // Discard a previous command message when telemetry reports a different mode or manual target.
            if (_fanControl != null
             && (_fanControl.CurrentMode != fanControl.CurrentMode
              || _fanControl.ManualDutyPercent != fanControl.ManualDutyPercent))
            {
                _controlOperationStatus = null;
            }

            _hardware                 = null;
            _information              = null;
            _informationGroupCategory = null;
            _state                    = null;
            _sensor                   = null;

            _fanControlHardware = hardware;
            _fanControl         = fanControl;
            _refreshRequired    = true;

            _sensorGroupKind   = null;
            _isFanControlGroup = false;
            _isStateGroup      = false;

            UpdateFanControlCapabilities();
        }

        /// <summary>
        /// Replaces the sensor model, notifies bindings of changed metadata and stale state.
        /// </summary>
        /// <param name="sensor">The latest sensor model.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="sensor"/> is <see langword="null"/>.
        /// </exception>
        private void UpdateSensor(SensorModel sensor)
        {
            sensor = sensor ?? throw new ArgumentNullException(nameof(sensor));

            if (ReferenceEquals(_sensor, sensor))
            {
                return;
            }

            var previous = _sensor;
            var wasStale = IsSensorStale;

            _sensor          = sensor;
            _refreshRequired = true;

            if (previous == null)
            {
                OnPropertyChanged(nameof(CanShowSensorHistory ));
                OnPropertyChanged(nameof(CanShowSensorWarnings));
                OnPropertyChanged(nameof(CanPinOnScreenDisplay));
                OnPropertyChanged(nameof(HasSensorActions     ));
            }

            if (!StringComparer.Ordinal.Equals(previous?.SensorID, sensor.SensorID))
            {
                OnPropertyChanged(nameof(SensorID         ));
                OnPropertyChanged(nameof(CanFavoriteSensor));
            }

            var unitChanged = !StringComparer.Ordinal.Equals(previous?.Unit, sensor.Unit);

            if (unitChanged)
            {
                OnPropertyChanged(nameof(SensorUnit));
            }

            if (unitChanged || previous?.SensorKind != sensor.SensorKind)
            {
                OnPropertyChanged(nameof(SensorHistoryUnit));
            }

            var isStale = IsSensorStale;

            if (wasStale != isStale)
            {
                OnPropertyChanged(nameof(IsSensorStale));
            }

            if (wasStale != isStale || (isStale && previous?.StaleAfterMissingValues != sensor.StaleAfterMissingValues))
            {
                OnPropertyChanged(nameof(StaleSensorToolTip));
            }
        }

        /// <summary>
        /// Updates fan control capabilities.
        /// </summary>
        private void UpdateFanControlCapabilities()
        {
            bool clientCanControl       = _hardwareMonitorClient is not IAuthorizedHardwareMonitorClient authorized
                                       || (authorized.Permissions & HardwareMonitorPermissions.ControlHardware)
                                          == HardwareMonitorPermissions.ControlHardware;

            bool supportsManualDuty     = clientCanControl && _fanControl?.CanSetManualDuty    == true;
            bool supportsAutomaticMode  = clientCanControl && _fanControl?.CanSetAutomaticMode == true;

            SupportsManualDuty    = supportsManualDuty;
            SupportsAutomaticMode = supportsAutomaticMode;
            CanSetManualDuty      = supportsManualDuty && !_isFanControlBusy;
            CanSetAutomaticMode   = supportsAutomaticMode && !_isFanControlBusy;
        }

        #endregion
    }
}
