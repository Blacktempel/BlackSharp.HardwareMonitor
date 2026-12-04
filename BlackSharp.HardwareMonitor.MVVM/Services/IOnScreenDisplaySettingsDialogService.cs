// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Opens the on-screen display settings dialog.
    /// </summary>
    public interface IOnScreenDisplaySettingsDialogService : IDisposable
    {
        #region Public

        /// <summary>
        /// Opens or activates the settings dialog for the on-screen display.
        /// </summary>
        /// <param name="viewModel">The on-screen display view model supplied to the dialog.</param>
        void Show(OnScreenDisplayViewModel viewModel);

        #endregion
    }
}
