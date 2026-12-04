// SPDX-License-Identifier: MPL-2.0

using Avalonia.Input;
using Avalonia.Interactivity;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Controls;

namespace BlackSharp.HardwareMonitor.UI.Views
{
    /// <summary>
    /// Presents the contents selected for a hardware export.
    /// </summary>
    public sealed partial class ExportWindow : HardwareMonitorWindow
    {
        #region Constructor

        /// <summary>
        /// Initializes the export selection window.
        /// </summary>
        public ExportWindow()
        {
            InitializeComponent();

            var viewModel = new ExportWindowViewModel();

            viewModel.CloseRequested += (_, options) => CloseWithResult(options);

            DataContext = viewModel;
        }

        #endregion

        #region Protected

        /// <summary>
        /// Focuses the first editable export option when the dialog loads.
        /// </summary>
        /// <param name="e">The loaded event arguments.</param>
        protected override void OnLoaded(RoutedEventArgs e)
        {
            base.OnLoaded(e);

            IncludeAllSMBIOSTablesCheckBox.Focus(NavigationMethod.Tab);
        }

        #endregion

        #region Private

        /// <summary>
        /// Closes the dialog with the selected options, or with no result when canceled.
        /// </summary>
        /// <param name="options">The selected export options.</param>
        private void CloseWithResult(HardwareExportOptions options)
        {
            Close(options);
        }

        #endregion
    }
}
