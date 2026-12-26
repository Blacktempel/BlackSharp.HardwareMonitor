// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Tests
{
    /// <summary>
    /// Provides a configurable in-memory hardware-monitor client for view-model tests.
    /// </summary>
    internal sealed class TestHardwareMonitorClient : IAuthorizedHardwareMonitorClient, IConfigurableHardwareMonitorClient
    {
        #region Properties

        /// <inheritdoc/>
        public HardwareMonitorSnapshot CurrentSnapshot { get; set; } = HardwareMonitorSnapshot.Empty;

        /// <inheritdoc/>
        public HardwareMonitorConnectionOptions ConnectionOptions { get; private set; } = new();

        /// <inheritdoc/>
        public TimeSpan UpdateInterval { get; set; } = TimeSpan.FromSeconds(1);

        /// <inheritdoc/>
        public TimeSpan? RediscoveryInterval { get; set; }

        /// <inheritdoc/>
        public HardwareMonitorHardwareOptions HardwareOptions { get; set; } = new();

        /// <inheritdoc/>
        public bool IncludeHiddenSensors { get; set; }

        /// <inheritdoc/>
        public HardwareMonitorAccessRole AccessRole { get; set; } = HardwareMonitorAccessRole.Administrator;

        /// <inheritdoc/>
        public HardwareMonitorPermissions Permissions { get; set; } = HardwareMonitorPermissions.All;

        /// <inheritdoc/>
        public TimeSpan ServiceUpdateInterval { get; set; } = TimeSpan.FromSeconds(1);

        /// <inheritdoc/>
        public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals { get; set; } = new();

        /// <summary>
        /// Gets or sets the automatic fan-control operation used by the test.
        /// </summary>
        public Func<string, string, HardwareMonitorCommandResult> AutomaticFanControl { get; set; } =
            (_, _) => HardwareMonitorCommandResult.Successful();

        /// <summary>
        /// Gets or sets the manual fan-control operation used by the test.
        /// </summary>
        public Func<string, string, int, HardwareMonitorCommandResult> ManualFanControl { get; set; } =
            (_, _, _) => HardwareMonitorCommandResult.Successful();

        /// <summary>
        /// Gets the most recently requested manual fan duty.
        /// </summary>
        public int? LastManualDutyPercent { get; private set; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public void ApplyConnectionOptions(HardwareMonitorConnectionOptions connectionOptions)
        {
            ConnectionOptions = connectionOptions?.Clone() ?? new HardwareMonitorConnectionOptions();
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(CurrentSnapshot);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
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
                ReportKind = options.ReportKind,
                Snapshot   = CurrentSnapshot,
            });
        }

        /// <inheritdoc/>
        public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(new ACPITableSnapshot());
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

            return Task.FromResult(AutomaticFanControl(hardwareID, controlID));
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
            string hardwareID,
            string controlID,
            int dutyPercent,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            LastManualDutyPercent = dutyPercent;

            return Task.FromResult(ManualFanControl(hardwareID, controlID, dutyPercent));
        }

        #endregion
    }
}
