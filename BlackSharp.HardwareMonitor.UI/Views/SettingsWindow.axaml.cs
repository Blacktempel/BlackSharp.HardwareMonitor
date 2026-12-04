// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Controls;
using BlackSharp.HardwareMonitor.UI.Services;

namespace BlackSharp.HardwareMonitor.UI.Views
{
    /// <summary>
    /// Provides the settings window implementation used by the hardware monitoring system.
    /// </summary>
    public sealed partial class SettingsWindow : HardwareMonitorWindow
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="SettingsWindow"/> class.
        /// </summary>
        public SettingsWindow()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="SettingsWindow"/> class.
        /// </summary>
        /// <param name="mainWindowViewModel">The main window view model used by the operation.</param>
        /// <param name="configurationDirectory">The data directory used by the current application process.</param>
        public SettingsWindow(MainWindowViewModel mainWindowViewModel, string configurationDirectory)
        {
            var viewModel = new SettingsWindowViewModel(
                mainWindowViewModel,
                new AvaloniaApplicationRestartService(this),
                new AvaloniaSettingsDirectoryService(configurationDirectory),
                new HardwareMonitorTrayStartupService());

            viewModel.CloseRequested += (_, _) => Close();

            DataContext = viewModel;

            InitializeComponent();
        }

        #endregion
    }
}
