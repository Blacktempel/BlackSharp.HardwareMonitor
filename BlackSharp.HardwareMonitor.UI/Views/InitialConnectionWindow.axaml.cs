// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Controls;

namespace BlackSharp.HardwareMonitor.UI.Views
{
    /// <summary>
    /// Presents the one-time choice between local and remote hardware monitoring.
    /// </summary>
    public sealed partial class InitialConnectionWindow : HardwareMonitorWindow
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="InitialConnectionWindow"/> class.
        /// </summary>
        public InitialConnectionWindow()
        {
            InitializeComponent();

            var viewModel = new InitialConnectionWindowViewModel();

            viewModel.CloseRequested += (_, mode) => CloseWithResult(mode);

            DataContext = viewModel;
        }

        #endregion

        #region Private

        /// <summary>
        /// Closes the window with the selected initial connection mode.
        /// </summary>
        /// <param name="mode">The selected mode, or <see langword="null"/> when setup was canceled.</param>
        private void CloseWithResult(InitialConnectionMode? mode)
        {
            Close(mode);
        }

        #endregion
    }
}
