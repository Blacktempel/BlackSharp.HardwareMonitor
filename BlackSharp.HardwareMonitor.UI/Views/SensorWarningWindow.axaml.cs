// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Controls;

namespace BlackSharp.HardwareMonitor.UI.Views
{
    /// <summary>
    /// Presents service-owned warning rules for one sensor.
    /// </summary>
    public sealed partial class SensorWarningWindow : HardwareMonitorWindow
    {
        #region Constructor

        /// <summary>
        /// Initializes the window's controls.
        /// </summary>
        public SensorWarningWindow()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Initializes the window and sets its warning editor view model.
        /// </summary>
        /// <param name="session">The connected service session.</param>
        /// <param name="sensor">The selected sensor.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="session"/> or <paramref name="sensor"/> is <see langword="null"/>.
        /// </exception>
        public SensorWarningWindow(HardwareMonitorSessionViewModel session, HardwareTreeNodeViewModel sensor)
            : this()
        {
            var viewModel = new SensorWarningWindowViewModel(session, sensor);

            viewModel.CloseRequested += (_, _) => Close();

            DataContext = viewModel;
        }

        #endregion
    }
}
