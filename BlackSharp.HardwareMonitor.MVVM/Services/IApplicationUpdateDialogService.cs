// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Presents an available application update for confirmation.
    /// </summary>
    public interface IApplicationUpdateDialogService
    {
        #region Public

        /// <summary>
        /// Shows the available version, its release notes and asks whether to continue.
        /// </summary>
        /// <param name="update">The update to present.</param>
        /// <returns>A task that returns <see langword="true"/> when the user confirms, or <see langword="false"/> otherwise.</returns>
        Task<bool> ConfirmAsync(ApplicationUpdateResult update);

        #endregion
    }
}
