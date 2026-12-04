// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// View model for the export selection dialog.
    /// </summary>
    public sealed class ExportWindowViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Initializes the export and cancellation commands.
        /// </summary>
        public ExportWindowViewModel()
        {
            CancelCommand = new RelayCommand(() => CloseRequested?.Invoke(this, null));

            ExportCommand = new RelayCommand(() => CloseRequested?.Invoke(this, new HardwareExportOptions
            {
                IncludeHardwareData    = IncludeHardwareData,
                IncludeSensorHistory   = IncludeSensorHistory,
                IncludeScreenshot      = IncludeScreenshot,
                IncludeACPITables      = IncludeACPITables,
                IncludeAllSMBIOSTables = IncludeAllSMBIOSTables,
            }));
        }

        #endregion

        #region Fields

        private bool _includeHardwareData    = true;
        private bool _includeSensorHistory   = true;
        private bool _includeScreenshot      = true;
        private bool _includeACPITables      = true;
        private bool _includeAllSMBIOSTables = true;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the command that cancels the export dialog.
        /// </summary>
        public IRelayCommand CancelCommand { get; }

        /// <summary>
        /// Gets the command that accepts the selected export contents.
        /// </summary>
        public IRelayCommand ExportCommand { get; }

        /// <summary>
        /// Gets whether the mandatory readable report is selected.
        /// </summary>
        public bool IncludeReport => true;

        /// <summary>
        /// Gets or sets whether the hardware snapshot is exported.
        /// </summary>
        public bool IncludeHardwareData
        {
            get => _includeHardwareData;
            set => SetField(ref _includeHardwareData, value);
        }

        /// <summary>
        /// Gets or sets whether retained sensor history is exported.
        /// </summary>
        public bool IncludeSensorHistory
        {
            get => _includeSensorHistory;
            set => SetField(ref _includeSensorHistory, value);
        }

        /// <summary>
        /// Gets or sets whether a screenshot is exported.
        /// </summary>
        public bool IncludeScreenshot
        {
            get => _includeScreenshot;
            set => SetField(ref _includeScreenshot, value);
        }

        /// <summary>
        /// Gets or sets whether raw ACPI tables are exported.
        /// </summary>
        public bool IncludeACPITables
        {
            get => _includeACPITables;
            set => SetField(ref _includeACPITables, value);
        }

        /// <summary>
        /// Gets or sets whether the report includes all SMBIOS tables.
        /// </summary>
        public bool IncludeAllSMBIOSTables
        {
            get => _includeAllSMBIOSTables;
            set => SetField(ref _includeAllSMBIOSTables, value);
        }

        #endregion

        #region Events

        /// <summary>
        /// Supplies the selected export options, or <see langword="null"/> when canceled.
        /// </summary>
        public event EventHandler<HardwareExportOptions> CloseRequested;

        #endregion
    }
}
