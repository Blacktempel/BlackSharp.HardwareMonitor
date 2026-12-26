// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Connections
{
    /// <summary>
    /// Provides an in-memory client with cancellable discovery.
    /// A test can observe when discovery starts or the client is disposed.
    /// </summary>
    internal sealed class TestSensorWarningClient : IHardwareMonitorSensorWarningClient
    {
        #region Fields

        /// <summary>
        /// Signals that the session has requested discovery.
        /// </summary>
        private readonly TaskCompletionSource<bool> _discoveryStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        /// Signals that the session has disposed this client.
        /// </summary>
        private readonly TaskCompletionSource<bool> _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        #endregion

        #region Properties

        /// <summary>
        /// Gets a task that completes when discovery begins.
        /// </summary>
        internal Task DiscoveryStarted => _discoveryStarted.Task;

        /// <summary>
        /// Gets a task that completes when the client is disposed.
        /// </summary>
        internal Task Disposed => _disposed.Task;

        /// <inheritdoc/>
        public HardwareMonitorSnapshot CurrentSnapshot => HardwareMonitorSnapshot.Empty;

        /// <inheritdoc/>
        public HardwareMonitorHardwareOptions HardwareOptions { get; set; }

        /// <inheritdoc/>
        public bool IncludeHiddenSensors { get; set; }

        /// <inheritdoc/>
        public HardwareMonitorAccessRole AccessRole => HardwareMonitorAccessRole.User;

        /// <inheritdoc/>
        public HardwareMonitorPermissions Permissions => default;

        /// <inheritdoc/>
        public TimeSpan ServiceUpdateInterval => TimeSpan.Zero;

        /// <inheritdoc/>
        public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals => new();

        /// <inheritdoc/>
        public IReadOnlyList<string> ActiveSensorWarningRuleIDs => Array.Empty<string>();

        #endregion

        #region Public

        /// <inheritdoc/>
        public async Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
        {
            _discoveryStarted.TrySetResult(true);

            await Task.Delay(Timeout.Infinite, cancellationToken);

            return CurrentSnapshot;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _disposed.TrySetResult(true);
        }

        /// <inheritdoc/>
        public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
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
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public Task<IReadOnlyList<SensorWarningRule>> GetSensorWarningRulesAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public Task RemoveSensorWarningRuleAsync(string ruleID, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(
            string hardwareID,
            string controlID,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
            string hardwareID,
            string controlID,
            int dutyPercent,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public Task UpsertSensorWarningRuleAsync(SensorWarningRule rule, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        #endregion
    }
}
