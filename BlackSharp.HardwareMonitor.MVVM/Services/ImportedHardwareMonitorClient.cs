// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.History;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Exposes one imported hardware snapshot through a read-only client abstraction.
    /// </summary>
    public sealed class ImportedHardwareMonitorClient :
        IConfigurableHardwareMonitorClient,
        IAuthorizedHardwareMonitorClient,
        IHardwareMonitorServiceInformationClient,
        IHardwareMonitorCapabilitiesClient,
        IRecordedSensorHistoryClient
    {
        #region Constructor

        /// <summary>
        /// Initializes a new imported hardware monitor client.
        /// </summary>
        /// <param name="snapshot">The immutable snapshot exposed by the client.</param>
        /// <param name="sourceOperatingSystem">The operating system description stored with the snapshot.</param>
        /// <param name="historyDatabase">The recorded sensor history, if imported from SQLite.</param>
        public ImportedHardwareMonitorClient(
            HardwareMonitorSnapshot snapshot,
            string sourceOperatingSystem,
            SensorHistoryDatabase historyDatabase = null)
        {
            CurrentSnapshot        = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
            ServiceOperatingSystem = sourceOperatingSystem ?? string.Empty;

            _historyDatabase       = historyDatabase;

            SensorHistory          = new SensorHistoryStore(
                TimeSpan.FromMinutes(HardwareMonitorSettings.DefaultSensorHistoryDurationMinutes));
            Capabilities           = new HardwareMonitorProtocolCapabilities
            {
                SupportsRecordedSensorHistory = historyDatabase != null,
            };
        }

        #endregion

        #region Fields

        /// <summary>
        /// References the imported sensor-history database.
        /// </summary>
        private readonly SensorHistoryDatabase _historyDatabase;

        #endregion

        #region Properties

        /// <inheritdoc/>
        public HardwareMonitorSnapshot CurrentSnapshot { get; }

        /// <summary>
        /// Gets the in-memory sensor history store.
        /// </summary>
        public SensorHistoryStore SensorHistory { get; }

        /// <inheritdoc/>
        public HardwareMonitorProtocolCapabilities Capabilities { get; }

        /// <summary>
        /// Gets the newest recorded timestamp for an imported SQLite database.
        /// </summary>
        public DateTime? RecordedHistoryEndUtc => _historyDatabase?.LatestTimestampUtc;

        /// <inheritdoc/>
        public HardwareMonitorConnectionOptions ConnectionOptions { get; } = new()
        {
            Host = string.Empty,
        };

        /// <inheritdoc/>
        public HardwareMonitorHardwareOptions HardwareOptions
        {
            get => new();
            set => throw new NotSupportedException("Imported hardware data is read-only.");
        }

        /// <inheritdoc/>
        public bool IncludeHiddenSensors
        {
            get => true;
            set => throw new NotSupportedException("Imported hardware data is read-only.");
        }

        /// <inheritdoc/>
        public TimeSpan UpdateInterval
        {
            get => TimeSpan.Zero;
            set => throw new NotSupportedException("Imported hardware data is read-only.");
        }

        /// <inheritdoc/>
        public TimeSpan? RediscoveryInterval
        {
            get => null;
            set => throw new NotSupportedException("Imported hardware data is read-only.");
        }

        /// <inheritdoc/>
        public HardwareMonitorAccessRole AccessRole => HardwareMonitorAccessRole.None;

        /// <inheritdoc/>
        public HardwareMonitorPermissions Permissions => HardwareMonitorPermissions.ReadMonitoringData;

        /// <inheritdoc/>
        public TimeSpan ServiceUpdateInterval => TimeSpan.Zero;

        /// <inheritdoc/>
        public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals { get; } = new();

        /// <inheritdoc/>
        public string ServiceOperatingSystem { get; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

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

            throw new NotSupportedException("The original report is not embedded in imported hardware data.");
        }

        /// <inheritdoc/>
        public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            throw new NotSupportedException("Imported hardware data does not contain ACPI tables.");
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(CurrentSnapshot);
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(
            string hardwareID,
            string controlID,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(HardwareMonitorCommandResult.Failed("Imported hardware data is read-only."));
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
            string hardwareID,
            string controlID,
            int dutyPercent,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(HardwareMonitorCommandResult.Failed("Imported hardware data is read-only."));
        }

        /// <inheritdoc/>
        public void ApplyConnectionOptions(HardwareMonitorConnectionOptions connectionOptions)
        {
            throw new NotSupportedException("Imported hardware data is read-only.");
        }

        /// <inheritdoc/>
        public Task<IReadOnlyList<SensorHistoryPoint>> GetRecordedSensorHistoryAsync(
            string hardwareID,
            string sensorID,
            DateTime startUtc,
            DateTime endUtc,
            int maximumSamples,
            CancellationToken cancellationToken)
        {
            if (_historyDatabase == null)
            {
                throw new InvalidOperationException("The imported data has no recorded sensor history.");
            }

            return _historyDatabase.ReadAsync(
                hardwareID,
                sensorID,
                startUtc,
                endUtc,
                maximumSamples,
                cancellationToken);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
        }

        #endregion
    }
}
