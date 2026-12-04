// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Provides platform-specific presentation of the hardware monitor settings dialog.
    /// </summary>
    public interface ISettingsDialogService : IDisposable
    {
        #region Public

        /// <summary>
        /// Shows or activates the settings dialog for the specified main window view model.
        /// </summary>
        /// <param name="mainWindowViewModel">The view model used by the settings dialog.</param>
        void Show(MainWindowViewModel mainWindowViewModel);

        #endregion
    }
}
