// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Controls;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.UI.Views
{
    /// <summary>
    /// Provides the connection window implementation used by the hardware monitoring system.
    /// </summary>
    public sealed partial class ConnectionWindow : HardwareMonitorWindow
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectionWindow"/> class.
        /// </summary>
        public ConnectionWindow()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectionWindow"/> class.
        /// </summary>
        /// <param name="profile">The hardware or device profile that controls interpretation of the data.</param>
        /// <param name="isNew">The is new used by the operation.</param>
        /// <param name="session">The session used by the operation.</param>
        /// <param name="clientFactory">Creates the temporary client for a connection test, if supported.</param>
        /// <param name="localConnectionOptions">The current local service connection options.</param>
        /// <param name="serviceOnly">Shows only the shared service-settings editor.</param>
        public ConnectionWindow(
            HardwareMonitorConnectionProfile profile,
            bool isNew,
            HardwareMonitorSessionViewModel session,
            IHardwareMonitorClientFactory clientFactory = null,
            HardwareMonitorConnectionOptions localConnectionOptions = null,
            bool serviceOnly = false)
            : this()
        {
            var viewModel = new ConnectionWindowViewModel(
                profile,
                isNew,
                session,
                clientFactory,
                localConnectionOptions,
                serviceOnly);

            viewModel.CloseRequested += OnCloseRequested;
            DataContext               = viewModel;

            Closed += OnClosed;
        }

        #endregion

        #region Private

        /// <summary>
        /// Closes the dialog with the saved profile or no result.
        /// </summary>
        /// <param name="sender">The connection editor.</param>
        /// <param name="profile">The saved connection profile, if any.</param>
        private void OnCloseRequested(object sender, HardwareMonitorConnectionProfile profile)
        {
            Close(profile);
        }

        /// <summary>
        /// Handles closed notifications and updates the associated state.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The data associated with the event.</param>
        private void OnClosed(object sender, EventArgs e)
        {
            Closed -= OnClosed;

            if (DataContext is ConnectionWindowViewModel viewModel)
            {
                viewModel.CloseRequested -= OnCloseRequested;
                viewModel.Dispose();
            }
        }

        #endregion
    }
}
