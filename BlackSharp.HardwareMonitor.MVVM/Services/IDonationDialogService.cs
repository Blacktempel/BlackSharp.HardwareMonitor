// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Defines platform-specific presentation of the donation dialog.
    /// </summary>
    public interface IDonationDialogService
    {
        #region Public

        /// <summary>
        /// Shows the donation dialog.
        /// </summary>
        /// <returns>A task that represents the asynchronous operation.</returns>
        Task ShowDonationAsync();

        #endregion
    }
}
