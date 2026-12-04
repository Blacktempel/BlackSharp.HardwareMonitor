// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Selects the optional parts of an export; the text report is always included.
    /// </summary>
    public sealed class HardwareExportOptions
    {
        #region Properties

        /// <summary>
        /// Gets or sets whether the machine-readable hardware snapshot is written.
        /// </summary>
        public bool IncludeHardwareData { get; init; } = true;

        /// <summary>
        /// Gets or sets whether retained sensor history is exported to a SQLite database.
        /// </summary>
        public bool IncludeSensorHistory { get; init; } = true;

        /// <summary>
        /// Gets or sets whether a sensor-tree screenshot is written.
        /// </summary>
        public bool IncludeScreenshot { get; init; } = true;

        /// <summary>
        /// Gets or sets whether raw ACPI tables are read from the selected service and written.
        /// </summary>
        public bool IncludeACPITables { get; init; } = true;

        /// <summary>
        /// Gets or sets whether the report includes every SMBIOS table.
        /// </summary>
        public bool IncludeAllSMBIOSTables { get; init; } = true;

        /// <summary>
        /// Gets the report detail level corresponding to the SMBIOS selection.
        /// </summary>
        public HardwareMonitorReportKind ReportKind => IncludeAllSMBIOSTables
            ? HardwareMonitorReportKind.Extended
            : HardwareMonitorReportKind.Standard;

        #endregion
    }
}
