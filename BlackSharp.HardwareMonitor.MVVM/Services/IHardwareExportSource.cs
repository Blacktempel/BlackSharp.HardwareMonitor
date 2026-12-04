// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Supplies report and firmware data for a hardware export.
    /// </summary>
    public interface IHardwareExportSource
    {
        #region Public

        /// <summary>
        /// Reads the selected hardware report and its export metadata.
        /// </summary>
        /// <param name="reportKind">The requested report detail level.</param>
        /// <param name="includeHistory">Whether to capture the retained sensor history.</param>
        /// <param name="cancellationToken">Cancels report collection.</param>
        /// <returns>The report with its source metadata and optional sensor history.</returns>
        Task<HardwareReportExportRequest> CreateReportAsync(
            HardwareMonitorReportKind reportKind,
            bool includeHistory,
            CancellationToken cancellationToken);

        /// <summary>
        /// Retrieves ACPI tables from the monitored service.
        /// </summary>
        /// <param name="cancellationToken">Cancels the table request.</param>
        /// <returns>The ACPI table snapshot.</returns>
        Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken);

        #endregion
    }
}
