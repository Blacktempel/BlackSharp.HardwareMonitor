// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.ComponentModel;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Represents one hardware category in the export dialog.
    /// </summary>
    public sealed class ExportCategoryViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Creates a selected category with its localized display name.
        /// </summary>
        /// <param name="hardwareKind">The hardware category represented by the checkbox.</param>
        internal ExportCategoryViewModel(HardwareKind hardwareKind)
        {
            HardwareKind = hardwareKind;
            DisplayName  = HardwareMonitorTranslation.GetHardwareKindName(hardwareKind);
        }

        #endregion

        #region Fields

        private bool _isSelected = true;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the hardware category represented by the checkbox.
        /// </summary>
        public HardwareKind HardwareKind { get; }

        /// <summary>
        /// Gets the localized category name.
        /// </summary>
        public string DisplayName { get; }

        /// <summary>
        /// Gets or sets whether to include the category in this export.
        /// </summary>
        public bool IsSelected
        {
            get => _isSelected;
            set => SetField(ref _isSelected, value);
        }

        #endregion
    }
}
