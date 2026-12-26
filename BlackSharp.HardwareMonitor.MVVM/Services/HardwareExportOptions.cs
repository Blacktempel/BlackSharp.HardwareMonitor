// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Selects parts of an export.
    /// </summary>
    public sealed class HardwareExportOptions
    {
        #region Fields

        private readonly bool _includeACPITables      = true;
        private readonly bool _includeAllSMBIOSTables = true;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the hardware categories selected for the export.
        /// </summary>
        public HardwareKind[] Categories { get; init; } = new HardwareMonitorReportOptions().Categories;

        /// <summary>
        /// Gets or sets whether to include the name of the monitored computer.
        /// </summary>
        public bool IncludeComputerName { get; init; } = false;

        /// <summary>
        /// Gets or sets whether to include the account name in the report.
        /// </summary>
        public bool IncludeUserName { get; init; } = false;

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
        public bool IncludeACPITables
        {
            get => _includeACPITables && Categories.Contains(HardwareKind.ACPI);
            init => _includeACPITables = value;
        }

        /// <summary>
        /// Gets or sets whether the report includes every SMBIOS table.
        /// </summary>
        public bool IncludeAllSMBIOSTables
        {
            get => _includeAllSMBIOSTables && Categories.Contains(HardwareKind.Firmware);
            init => _includeAllSMBIOSTables = value;
        }

        /// <summary>
        /// Gets the report detail level corresponding to the SMBIOS selection.
        /// </summary>
        public HardwareMonitorReportKind ReportKind => IncludeAllSMBIOSTables
            ? HardwareMonitorReportKind.Extended
            : HardwareMonitorReportKind.Standard;

        /// <summary>
        /// Gets the report request for the selected hardware categories and identity settings.
        /// </summary>
        public HardwareMonitorReportOptions ReportOptions => new()
        {
            Categories          = Categories,
            IncludeComputerName = IncludeComputerName,
            IncludeUserName     = IncludeUserName,
            ReportKind          = ReportKind,
        };

        #endregion
    }
}
