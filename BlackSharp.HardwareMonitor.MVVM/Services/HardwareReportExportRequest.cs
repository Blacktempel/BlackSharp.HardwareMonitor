// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Describes a report and its matching snapshot for platform-specific export.
    /// </summary>
    public sealed class HardwareReportExportRequest
    {
        #region Constructor

        /// <summary>
        /// Initializes a new hardware report export request.
        /// </summary>
        /// <param name="report">The report and matching hardware snapshot.</param>
        /// <param name="sourceDisplayName">The display name of the captured system.</param>
        /// <param name="sourceOperatingSystem">The operating system description of the captured system.</param>
        /// <param name="sensorHistories">The captured sensor histories.</param>
        public HardwareReportExportRequest(
            HardwareMonitorReportResult report,
            string sourceDisplayName,
            string sourceOperatingSystem,
            SensorHistorySeries[] sensorHistories = null)
        {
            Report                = report ?? throw new ArgumentNullException(nameof(report));
            SourceDisplayName     = sourceDisplayName     ?? string.Empty;
            SourceOperatingSystem = sourceOperatingSystem ?? string.Empty;
            SensorHistories       = sensorHistories ?? Array.Empty<SensorHistorySeries>();
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the report and matching hardware snapshot.
        /// </summary>
        public HardwareMonitorReportResult Report { get; }

        /// <summary>
        /// Gets the display name of the captured system.
        /// </summary>
        public string SourceDisplayName { get; }

        /// <summary>
        /// Gets the operating system description of the captured system.
        /// </summary>
        public string SourceOperatingSystem { get; }

        /// <summary>
        /// Gets the captured sensor histories.
        /// </summary>
        public SensorHistorySeries[] SensorHistories { get; }

        #endregion
    }
}
