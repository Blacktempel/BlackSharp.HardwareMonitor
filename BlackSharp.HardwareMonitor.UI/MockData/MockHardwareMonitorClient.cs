// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.UI.MockData
{
    /// <summary>
    /// Provides the mock hardware monitor client implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class MockHardwareMonitorClient :
        IConfigurableHardwareMonitorClient,
        IHardwareMonitorAdministrationClient,
        IHardwareMonitorCapabilitiesClient,
        IHardwareMonitorLatencyClient,
        IHardwareMonitorServiceInformationClient,
        IHardwareMonitorSensorWarningClient
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="MockHardwareMonitorClient"/> class.
        /// </summary>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <param name="systemName">The system name used by the operation.</param>
        /// <param name="operatingSystem">The operating system used by the operation.</param>
        /// <param name="accessRole">The access role used by the operation.</param>
        /// <param name="connectionFailureMessage">The connection failure message used by the operation.</param>
        /// <param name="includeDesignerPresentation">Whether to include visual states used only by the designer.</param>
        /// <param name="influencePolicy">The service operations allowed by the simulated policy.</param>
        public MockHardwareMonitorClient(
            HardwareMonitorConnectionOptions connectionOptions,
            string systemName,
            string operatingSystem,
            HardwareMonitorAccessRole accessRole,
            string connectionFailureMessage = null,
            bool includeDesignerPresentation = false,
            HardwareMonitorServiceInfluencePolicy influencePolicy = HardwareMonitorServiceInfluencePolicy.All)
        {
            _connectionFailureMessage = connectionFailureMessage;

            ConnectionOptions      = connectionOptions?.Clone() ?? new HardwareMonitorConnectionOptions();
            ServiceOperatingSystem = operatingSystem ?? string.Empty;
            AccessRole             = accessRole;
            Permissions            = accessRole == HardwareMonitorAccessRole.User
                ? HardwareMonitorPermissions.User
                : HardwareMonitorPermissions.All;
            Capabilities = new HardwareMonitorProtocolCapabilities
            {
                Permissions              = Permissions,
                InfluencePolicy          = influencePolicy,
                ServiceStartupPriority   = _serviceStartupPriority,
                UpdateWithoutSubscribers = true,
            };
            CurrentSnapshot        = CreateSnapshot(systemName, includeDesignerPresentation);

            if (includeDesignerPresentation)
            {
                var hardwareID = CurrentSnapshot.Hardware[0].HardwareID;

                _sensorWarningRules.Add(new SensorWarningRule
                {
                    HardwareID = hardwareID,
                    SensorID   = "temperature",
                    Comparison = SensorWarningComparison.Above,
                    Threshold  = 75,
                });

                _sensorWarningRules.Add(new SensorWarningRule
                {
                    HardwareID = hardwareID,
                    SensorID   = "temperature",
                    Comparison = SensorWarningComparison.Below,
                    Threshold  = 30,
                });
            }
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the connection failure message state associated with this instance.
        /// </summary>
        private readonly string _connectionFailureMessage;

        /// <summary>
        /// Stores the service autostart priority selected in the preview.
        /// </summary>
        private HardwareMonitorServiceStartupPriority _serviceStartupPriority =
            HardwareMonitorServiceStartupPriority.Normal;

        /// <summary>
        /// Holds the editable warning rules shown in designer previews.
        /// </summary>
        private readonly List<SensorWarningRule> _sensorWarningRules = new();

        /// <summary>
        /// Stores the known credentials entries used by this component.
        /// </summary>
        private IReadOnlyList<HardwareMonitorCredentialInfo> _credentials =
        [
            new HardwareMonitorCredentialInfo
            {
                ID      = "local",
                Name    = "Local",
                Role    = HardwareMonitorAccessRole.Local,
                Enabled = true,
            },
            new HardwareMonitorCredentialInfo
            {
                ID      = "administrator",
                Name    = "Administrator",
                Role    = HardwareMonitorAccessRole.Administrator,
                Enabled = true,
            },
            new HardwareMonitorCredentialInfo
            {
                ID      = "user",
                Name    = "User",
                Role    = HardwareMonitorAccessRole.User,
                Enabled = true,
            },
        ];

        #endregion

        #region Properties

        /// <inheritdoc/>
        public HardwareMonitorProtocolCapabilities Capabilities { get; }

        /// <inheritdoc/>
        public HardwareMonitorAccessRole AccessRole { get; }

        /// <inheritdoc/>
        public IReadOnlyList<string> ActiveSensorWarningRuleIDs => Array.Empty<string>();

        /// <inheritdoc/>
        public HardwareMonitorConnectionOptions ConnectionOptions { get; private set; }

        /// <inheritdoc/>
        public HardwareMonitorSnapshot CurrentSnapshot { get; private set; }

        /// <inheritdoc/>
        public HardwareMonitorHardwareOptions HardwareOptions { get; set; } = new();

        /// <inheritdoc/>
        public bool IncludeHiddenSensors { get; set; }

        /// <inheritdoc/>
        public HardwareMonitorPermissions Permissions { get; }

        /// <inheritdoc/>
        public TimeSpan? RediscoveryInterval { get; set; }

        /// <inheritdoc/>
        public string ServiceOperatingSystem { get; }

        /// <inheritdoc/>
        public TimeSpan ServiceUpdateInterval { get; private set; } =
            HardwareMonitorProtocolDefaults.DefaultServiceUpdateInterval;

        /// <inheritdoc/>
        public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals { get; private set; } = new();

        /// <inheritdoc/>
        public TimeSpan UpdateInterval { get; set; } = TimeSpan.FromSeconds(1);

        #endregion

        #region Public

        /// <inheritdoc/>
        public void ApplyConnectionOptions(HardwareMonitorConnectionOptions connectionOptions)
        {
            ConnectionOptions = connectionOptions?.Clone() ?? new HardwareMonitorConnectionOptions();
        }

        /// <inheritdoc/>
        public void Dispose()
        {
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!string.IsNullOrWhiteSpace(_connectionFailureMessage))
            {
                throw new InvalidOperationException(_connectionFailureMessage);
            }

            return Task.FromResult(CurrentSnapshot);
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
            HardwareMonitorReportKind reportKind,
            CancellationToken cancellationToken)
        {
            return GetHardwareReportAsync(new HardwareMonitorReportOptions { ReportKind = reportKind }, cancellationToken);
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
            HardwareMonitorReportOptions options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(new HardwareMonitorReportResult
            {
                ReportText = "MOSAIC designer report",
                ReportKind = options.ReportKind,
                Snapshot   = CurrentSnapshot,
            });
        }

        /// <inheritdoc/>
        public Task<IReadOnlyList<SensorWarningRule>> GetSensorWarningRulesAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult<IReadOnlyList<SensorWarningRule>>(
                _sensorWarningRules.Select(rule => rule.Clone()).ToArray());
        }

        /// <inheritdoc/>
        public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(new ACPITableSnapshot());
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorServiceConfigurationResult> GetServiceConfigurationAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(new HardwareMonitorServiceConfigurationResult
            {
                Configuration = new HardwareMonitorServiceConfiguration
                {
                    Language                        = "en-US",
                    Host                            = ConnectionOptions.Host,
                    Port                            = ConnectionOptions.Port,
                    ServiceUpdateInterval           = ServiceUpdateInterval,
                    HardwareCategoryUpdateIntervals = HardwareCategoryUpdateIntervals.Clone(),
                    RediscoveryInterval             = RediscoveryInterval,
                    IncludeHiddenSensors            = IncludeHiddenSensors,
                    HardwareOptions                 = HardwareMonitorHardwareOptions.CloneOrDefault(HardwareOptions),
                    KeepServiceRunningOnExit        = true,
                    ServiceStartupPriority          = _serviceStartupPriority,
                    AllowRemoteConnections          = true,
                    UseTLS                          = ConnectionOptions.UseTLS,
                },
                Credentials = _credentials,
            });
        }

        /// <inheritdoc/>
        public Task<long> MeasureRoundTripDurationAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(12L);
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(CurrentSnapshot);
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorCommandResult> RestartServiceAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(HardwareMonitorCommandResult.Successful());
        }

        /// <inheritdoc/>
        public Task RemoveSensorWarningRuleAsync(string ruleID, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _sensorWarningRules.RemoveAll(rule => string.Equals(rule.ID, ruleID, StringComparison.OrdinalIgnoreCase));

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task SetServiceUpdateIntervalAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            ServiceUpdateInterval = interval;

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task SetHardwareCategoryUpdateIntervalsAsync(
            HardwareCategoryUpdateIntervals intervals,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            HardwareCategoryUpdateIntervals = intervals?.Clone() ?? new HardwareCategoryUpdateIntervals();

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorCommandResult> ShutdownServiceAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(HardwareMonitorCommandResult.Successful());
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(
            string hardwareID,
            string controlID,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(HardwareMonitorCommandResult.Successful());
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
            string hardwareID,
            string controlID,
            int dutyPercent,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(HardwareMonitorCommandResult.Successful());
        }

        /// <inheritdoc/>
        public Task UpdateCredentialsAsync(
            IReadOnlyList<HardwareMonitorCredentialUpdate> credentials,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _credentials = credentials?
                .Select(credential => new HardwareMonitorCredentialInfo
                {
                    ID      = credential.ID,
                    Name    = credential.Name,
                    Role    = credential.Role,
                    Enabled = credential.Enabled,
                })
                .ToArray() ?? Array.Empty<HardwareMonitorCredentialInfo>();

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task UpsertSensorWarningRuleAsync(SensorWarningRule rule, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var index = _sensorWarningRules.FindIndex(existing =>
                string.Equals(existing.ID, rule.ID, StringComparison.OrdinalIgnoreCase));

            if (index >= 0)
            {
                _sensorWarningRules[index] = rule.Clone();
            }
            else
            {
                _sensorWarningRules.Add(rule.Clone());
            }

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task UpdateServiceConfigurationAndCredentialsAsync(
            HardwareMonitorServiceConfiguration configuration,
            IReadOnlyList<HardwareMonitorCredentialUpdate> credentials,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.WhenAll(
                UpdateServiceConfigurationAsync(configuration, cancellationToken),
                UpdateCredentialsAsync(credentials, cancellationToken));
        }

        /// <inheritdoc/>
        public Task UpdateHardwareMonitoringAsync(
            HardwareMonitorSubscriptionOptions options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (options != null)
            {
                IncludeHiddenSensors = options.IncludeHiddenSensors;
                HardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(options.HardwareOptions);
                RediscoveryInterval  = options.RediscoveryInterval;
                UpdateInterval       = options.UpdateInterval;
            }

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task UpdateServiceConfigurationAsync(
            HardwareMonitorServiceConfiguration configuration,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (configuration != null)
            {
                _serviceStartupPriority         = configuration.ServiceStartupPriority ?? _serviceStartupPriority;
                ServiceUpdateInterval           = configuration.ServiceUpdateInterval;
                HardwareCategoryUpdateIntervals = configuration.HardwareCategoryUpdateIntervals?.Clone()
                    ?? new HardwareCategoryUpdateIntervals();
            }

            return Task.CompletedTask;
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a preview device with one battery-charge sensor.
        /// </summary>
        /// <param name="hardwareID">The device identifier.</param>
        /// <param name="name">The device name.</param>
        /// <param name="kind">The battery or UPS hardware category.</param>
        /// <param name="chargeLevel">The remaining charge percentage.</param>
        /// <param name="timestamp">The charge reading timestamp.</param>
        /// <returns>The preview device and its charge sensor.</returns>
        private static HardwareModel CreateBatteryChargeHardware(
            string hardwareID,
            string name,
            HardwareKind kind,
            double chargeLevel,
            DateTime timestamp)
        {
            var sensorSuffix = kind == HardwareKind.UPS
                ? "/Sensor/Level/ChargeLevel"
                : "/Sensor/ChargeLevel";

            return new HardwareModel
            {
                HardwareID   = hardwareID,
                Name         = name,
                HardwareKind = kind,
                Sensors      =
                [
                    CreateSensor(hardwareID + sensorSuffix, "Charge Level", SensorKind.Level, chargeLevel, "%", timestamp),
                ],
            };
        }

        /// <summary>
        /// Creates snapshot.
        /// </summary>
        /// <param name="systemName">The system name used by the operation.</param>
        /// <param name="includeDesignerPresentation">Whether to include visual states used only by the designer.</param>
        /// <returns>A new snapshot instance.</returns>
        private static HardwareMonitorSnapshot CreateSnapshot(string systemName, bool includeDesignerPresentation)
        {
            // Use a fixed preview topology and revision. Timestamp the sensor readings with the current time.
            var timestamp = DateTime.UtcNow;
            var prefix    = string.IsNullOrWhiteSpace(systemName)
                ? "designer"
                : systemName.Trim().ToLowerInvariant().Replace(' ', '-');

            return new HardwareMonitorSnapshot
            {
                SnapshotRevision                 = 42,
                SensorUpdateDurationMilliseconds = 18,
                TimestampUtc                     = timestamp,
                ProviderDiagnostics              =
                [
                    new ProviderDiscoveryStatusModel
                    {
                        Name                    = "CPU",
                        InitializationSucceeded = true,
                        DiscoverySucceeded      = true,
                        HardwareCount           = 1,
                        LastAttemptUtc          = timestamp,
                    },
                    new ProviderDiscoveryStatusModel
                    {
                        Name                    = "Storage",
                        InitializationSucceeded = true,
                        DiscoverySucceeded      = true,
                        HardwareCount           = 3,
                        LastAttemptUtc          = timestamp,
                    },
                    new ProviderDiscoveryStatusModel
                    {
                        Name                    = "Memory",
                        InitializationSucceeded = true,
                        DiscoverySucceeded      = false,
                        Error                   = "SMBus access failed.",
                        LastAttemptUtc          = timestamp,
                    },
                ],
                Hardware =
                [
                    new HardwareModel
                    {
                        HardwareID   = $"{prefix}/cpu/0",
                        Name         = "AMD Ryzen 9 7950X",
                        HardwareKind = HardwareKind.CPU,
                        Manufacturer = "AMD",
                        Model        = "Ryzen 9 7950X",
                        Sensors =
                        [
                            CreateSensor("temperature", "CPU Package", SensorKind.Temperature, 54.2, "°C", timestamp),
                            CreateSensor("load", "CPU Total", SensorKind.Load, 27.4, "%", timestamp),
                            CreateSensor("power", "CPU Package", SensorKind.Power, 86.7, "W", timestamp),
                        ],
                    },
                    new HardwareModel
                    {
                        HardwareID   = $"{prefix}/gpu/0",
                        Name         = "NVIDIA GeForce RTX 4090",
                        HardwareKind = HardwareKind.GPU,
                        Manufacturer = "NVIDIA",
                        Model        = "GeForce RTX 4090",
                        Sensors =
                        [
                            includeDesignerPresentation
                                ? CreateStaleSensor("temperature", "GPU Core", SensorKind.Temperature, 48.0, "°C", timestamp)
                                : CreateSensor("temperature", "GPU Core", SensorKind.Temperature, 48.0, "°C", timestamp),
                            CreateSensor("load", "GPU Core", SensorKind.Load, 16.8, "%", timestamp),
                            CreateSensor("fan", "GPU Fan", SensorKind.Fan, 980, "RPM", timestamp),
                        ],
                        Controls = includeDesignerPresentation
                            ? new[]
                            {
                                new ControlModel
                                {
                                    ControlID           = "fan-control",
                                    Name                = "GPU Fan",
                                    ControlKind         = ControlKind.Fan,
                                    CanWrite            = true,
                                    IsFanControl        = true,
                                    SensorID            = "fan",
                                    CurrentDutyPercent  = 40,
                                    CurrentMode         = FanControlMode.ManualDuty,
                                    CanSetManualDuty    = true,
                                    CanSetAutomaticMode = true,
                                },
                            }
                            : Array.Empty<ControlModel>(),
                    },
                    new HardwareModel
                    {
                        HardwareID   = $"{prefix}/memory/0",
                        Name         = "64 GB DDR5 Memory",
                        HardwareKind = HardwareKind.Memory,
                        Manufacturer = "Kingston",
                        Sensors =
                        [
                            CreateSensor("load", "Memory", SensorKind.Load, 41.3, "%", timestamp),
                            CreateSensor("used", "Used Memory", SensorKind.Data, 26.4, "GB", timestamp),
                        ],
                    },
                    new HardwareModel
                    {
                        HardwareID   = $"{prefix}/storage/0",
                        Name         = "Samsung SSD 990 PRO 2TB",
                        HardwareKind = HardwareKind.Storage,
                        Manufacturer = "Samsung",
                        Model        = "SSD 990 PRO 2TB",
                        State        = CreateDriveHealthState($"{prefix}/storage/0", "Good",
                            authenticityDetails: "The PCI controller vendor does not match this retail SSD model."),
                        Sensors =
                        [
                            CreateSensor("temperature", "Drive Temperature", SensorKind.Temperature, 39.0, "°C", timestamp),
                            CreateSensor("used", "Used Space", SensorKind.Load, 63.5, "%", timestamp),
                        ],
                    },
                    new HardwareModel
                    {
                        HardwareID   = $"{prefix}/storage/1",
                        Name         = "WD_BLACK SN850X 2TB",
                        HardwareKind = HardwareKind.Storage,
                        Manufacturer = "Western Digital",
                        Model        = "NVMe",
                        State        = CreateDriveHealthState($"{prefix}/storage/1", "Bad", "Available spare is below the device threshold (8% / 10%)."),
                    },
                    new HardwareModel
                    {
                        HardwareID   = $"{prefix}/storage/2",
                        Name         = "External USB drive",
                        HardwareKind = HardwareKind.Storage,
                        Model        = "USB",
                        State        = CreateDriveHealthState($"{prefix}/storage/2", "Good",
                            usageDetails: "Drive logs report 18,000 operating hours; the standard counter reports 12."),
                    },
                    .. (includeDesignerPresentation
                        ? new[]
                        {
                            CreateBatteryChargeHardware($"{prefix}/battery/0", "Notebook battery", HardwareKind.Battery, 76, timestamp),
                            CreateBatteryChargeHardware($"{prefix}/battery/1", "Wireless mouse battery", HardwareKind.Battery, 18, timestamp),
                            CreateBatteryChargeHardware($"{prefix}/ups/0", "UPS battery", HardwareKind.UPS, 7, timestamp),
                        }
                        : Array.Empty<HardwareModel>()),
                ],
            };
        }

        /// <summary>
        /// Creates SMART health state for a preview drive.
        /// </summary>
        /// <param name="hardwareID">The preview drive ID.</param>
        /// <param name="status">The invariant SMART health status.</param>
        /// <param name="details">The optional SMART explanation.</param>
        /// <param name="usageDetails">The optional usage discrepancy explanation.</param>
        /// <param name="authenticityDetails">The optional drive authenticity warning.</param>
        /// <returns>The preview drive state entries.</returns>
        private static IReadOnlyList<HardwareStateModel> CreateDriveHealthState(string hardwareID, string status, string details = null, string usageDetails = null, string authenticityDetails = null)
        {
            var healthState = new HardwareStateModel
            {
                StateID   = hardwareID + "/State/HealthStatus",
                Name      = "Health Status",
                StateKind = HardwareStateKind.Enumeration,
                Value     = string.IsNullOrEmpty(status) ? "Unknown" : status,
                RawValue  = status,
            };

            var state = new List<HardwareStateModel> { healthState };

            if (details != null)
            {
                state.Add(new HardwareStateModel
                {
                    StateID   = hardwareID + "/State/HealthDetails",
                    Name      = "Health Details",
                    StateKind = HardwareStateKind.Text,
                    Value     = details,
                });
            }

            if (usageDetails != null)
            {
                state.Add(new HardwareStateModel
                {
                    StateID   = hardwareID + "/State/UsageValidation",
                    Name      = "Drive usage check",
                    StateKind = HardwareStateKind.Enumeration,
                    Value     = usageDetails,
                    RawValue  = "UsageValidationDiscrepancy",
                });
            }

            if (authenticityDetails != null)
            {
                state.Add(new HardwareStateModel
                {
                    StateID   = hardwareID + StorageAuthenticityStatusExtensions.StateIDSuffix,
                    Name      = "Drive authenticity",
                    StateKind = HardwareStateKind.Enumeration,
                    Value     = authenticityDetails,
                    RawValue  = StorageAuthenticityStatus.ControllerMismatch.ToRawValue(),
                });
            }

            return state;
        }

        /// <summary>
        /// Creates sensor.
        /// </summary>
        /// <param name="id">The stable identifier associated with the target object.</param>
        /// <param name="name">The human-readable name associated with the target object.</param>
        /// <param name="kind">The kind used by the operation.</param>
        /// <param name="value">The value to use for create sensor.</param>
        /// <param name="unit">The unit used by the operation.</param>
        /// <param name="timestamp">The timestamp used by the operation.</param>
        /// <returns>A new sensor instance.</returns>
        private static SensorModel CreateSensor(
            string id,
            string name,
            SensorKind kind,
            double value,
            string unit,
            DateTime timestamp)
        {
            return new SensorModel
            {
                SensorID     = id,
                Name         = name,
                SensorKind   = kind,
                Value        = value,
                Unit         = unit,
                TimestampUtc = timestamp,
            };
        }

        /// <summary>
        /// Creates a preview sensor with a missing current reading and a retained last value.
        /// </summary>
        /// <param name="id">The sensor identifier.</param>
        /// <param name="name">The sensor name.</param>
        /// <param name="kind">The sensor kind.</param>
        /// <param name="lastValidValue">The last valid reading.</param>
        /// <param name="unit">The reading unit.</param>
        /// <param name="timestamp">The current snapshot time.</param>
        /// <returns>A stale sensor for the designer preview.</returns>
        private static SensorModel CreateStaleSensor(
            string id,
            string name,
            SensorKind kind,
            double lastValidValue,
            string unit,
            DateTime timestamp)
        {
            return new SensorModel
            {
                SensorID                = id,
                Name                    = name,
                SensorKind              = kind,
                LastValidValue          = lastValidValue,
                IsStale                 = true,
                StaleAfterMissingValues = 2,
                MissingValueStreak      = 2,
                Unit                    = unit,
                TimestampUtc            = timestamp.AddSeconds(-2),
            };
        }

        #endregion
    }
}
