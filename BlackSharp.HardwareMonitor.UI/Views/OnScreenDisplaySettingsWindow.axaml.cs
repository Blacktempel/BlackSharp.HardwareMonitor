// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Controls;

namespace BlackSharp.HardwareMonitor.UI.Views
{
    /// <summary>
    /// Displays editable on-screen display preferences.
    /// </summary>
    public sealed partial class OnScreenDisplaySettingsWindow : HardwareMonitorWindow
    {
        #region Constructor

        /// <summary>
        /// Creates the display settings window for the designer.
        /// </summary>
        public OnScreenDisplaySettingsWindow()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Creates the display settings dialog.
        /// </summary>
        /// <param name="display">The display to configure.</param>
        public OnScreenDisplaySettingsWindow(OnScreenDisplayViewModel display)
            : this()
        {
            var viewModel = new OnScreenDisplaySettingsWindowViewModel(display);

            viewModel.CloseRequested += (_, _) => Close();

            DataContext = viewModel;
        }

        #endregion
    }
}
