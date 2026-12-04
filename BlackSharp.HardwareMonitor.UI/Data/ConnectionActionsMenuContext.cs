// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;

namespace BlackSharp.HardwareMonitor.UI.Data
{
    /// <summary>
    /// Supplies the session and command sources for the connection actions menu.
    /// </summary>
    internal sealed class ConnectionActionsMenuContext
    {
        #region Constructor

        /// <summary>
        /// Initializes a context for a connection tab.
        /// </summary>
        /// <param name="viewModel">The main-window view model that owns the export command.</param>
        /// <param name="session">The session targeted by the menu.</param>
        public ConnectionActionsMenuContext(MainWindowViewModel viewModel, HardwareMonitorSessionViewModel session)
        {
            ViewModel = viewModel;
            Session   = session;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the main-window view model that owns the export command.
        /// </summary>
        public MainWindowViewModel ViewModel { get; }

        /// <summary>
        /// Gets the session targeted by the menu commands.
        /// </summary>
        public HardwareMonitorSessionViewModel Session { get; }

        #endregion
    }
}
