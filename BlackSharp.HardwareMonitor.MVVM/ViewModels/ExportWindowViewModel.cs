// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.ComponentModel;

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
            Categories = new HardwareMonitorReportOptions().Categories
                .Select(kind => new ExportCategoryViewModel(kind))
                .OrderBy(category => category.DisplayName, StringComparer.Create(Culture.GetCurrent(), true))
                .ToArray();

            // Observe each category checkbox for changes to the selection.
            foreach (var category in Categories)
            {
                category.PropertyChanged += OnCategoryChanged;
            }

            CancelCommand    = new RelayCommand(() => CloseRequested?.Invoke(this, null));
            ClearAllCommand  = new RelayCommand(() => AllSelected = false);
            ExportCommand    = new RelayCommand(Export, () => Categories.Any(category => category.IsSelected));
            SelectAllCommand = new RelayCommand(() => AllSelected = true);
        }

        #endregion

        #region Fields

        private bool _includeHardwareData    = true;
        private bool _includeSensorHistory   = true;
        private bool _includeScreenshot      = true;
        private bool _includeACPITables      = true;
        private bool _includeAllSMBIOSTables = true;
        private bool _includeComputerName    = false;
        private bool _includeUserName        = false;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the command that cancels the export dialog.
        /// </summary>
        public IRelayCommand CancelCommand { get; }

        /// <summary>
        /// Gets the command that clears the hardware selection.
        /// </summary>
        public IRelayCommand ClearAllCommand { get; }

        /// <summary>
        /// Gets the command that accepts the selected export contents.
        /// </summary>
        public IRelayCommand ExportCommand { get; }

        /// <summary>
        /// Gets the command that selects every hardware category.
        /// </summary>
        public IRelayCommand SelectAllCommand { get; }

        /// <summary>
        /// Gets the hardware categories available for export.
        /// </summary>
        public IReadOnlyList<ExportCategoryViewModel> Categories { get; }

        /// <summary>
        /// Gets the selected category count and the total number of categories.
        /// </summary>
        public string SelectionSummary => $"{Categories.Count(category => category.IsSelected)} / {Categories.Count}";

        /// <summary>
        /// Gets or sets whether all hardware categories are selected.
        /// </summary>
        public bool AllSelected
        {
            get => Categories.All(category => category.IsSelected);
            set
            {
                // Set the selection state of each category.
                foreach (var category in Categories)
                {
                    category.IsSelected = value;
                }
            }
        }

        /// <summary>
        /// Gets whether the ACPI category is selected.
        /// </summary>
        public bool IsACPISelected => Categories.Any(category => category.HardwareKind == HardwareKind.ACPI && category.IsSelected);

        /// <summary>
        /// Gets whether the firmware category is selected.
        /// </summary>
        public bool IsFirmwareSelected => Categories.Any(category => category.HardwareKind == HardwareKind.Firmware && category.IsSelected);

        /// <summary>
        /// Gets or sets whether to include the name of the monitored computer.
        /// </summary>
        public bool IncludeComputerName
        {
            get => _includeComputerName;
            set => SetField(ref _includeComputerName, value);
        }

        /// <summary>
        /// Gets or sets whether to include the account name in the report.
        /// </summary>
        public bool IncludeUserName
        {
            get => _includeUserName;
            set => SetField(ref _includeUserName, value);
        }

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
            get => _includeACPITables && IsACPISelected;
            set => SetField(ref _includeACPITables, value);
        }

        /// <summary>
        /// Gets or sets whether the report includes all SMBIOS tables.
        /// </summary>
        public bool IncludeAllSMBIOSTables
        {
            get => _includeAllSMBIOSTables && IsFirmwareSelected;
            set => SetField(ref _includeAllSMBIOSTables, value);
        }

        #endregion

        #region Events

        /// <summary>
        /// Supplies the selected export options, or <see langword="null"/> when canceled.
        /// </summary>
        public event EventHandler<HardwareExportOptions> CloseRequested;

        #endregion

        #region Private

        /// <summary>
        /// Publishes the selected categories and export settings.
        /// </summary>
        private void Export()
        {
            var categories = Categories.Where(category => category.IsSelected)
                                       .Select(category => category.HardwareKind)
                                       .ToArray();

            if (categories.Length == 0)
            {
                return;
            }

            CloseRequested?.Invoke(this, new HardwareExportOptions
            {
                Categories             = categories,
                IncludeHardwareData    = IncludeHardwareData,
                IncludeSensorHistory   = IncludeSensorHistory,
                IncludeScreenshot      = IncludeScreenshot,
                IncludeACPITables      = IncludeACPITables,
                IncludeAllSMBIOSTables = IncludeAllSMBIOSTables,
                IncludeComputerName    = IncludeComputerName,
                IncludeUserName        = IncludeUserName,
            });
        }

        /// <summary>
        /// Updates the aggregate selection and the available report options.
        /// </summary>
        /// <param name="sender">The category that changed.</param>
        /// <param name="e">The changed property.</param>
        private void OnCategoryChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(ExportCategoryViewModel.IsSelected) || sender is not ExportCategoryViewModel category)
            {
                return;
            }

            OnPropertyChanged(nameof(AllSelected));
            OnPropertyChanged(nameof(SelectionSummary));

            ExportCommand.NotifyCanExecuteChanged();

            if (category.HardwareKind == HardwareKind.ACPI)
            {
                OnPropertyChanged(nameof(IsACPISelected));
                OnPropertyChanged(nameof(IncludeACPITables));
            }
            else if (category.HardwareKind == HardwareKind.Firmware)
            {
                OnPropertyChanged(nameof(IsFirmwareSelected));
                OnPropertyChanged(nameof(IncludeAllSMBIOSTables));
            }
        }

        #endregion
    }
}
