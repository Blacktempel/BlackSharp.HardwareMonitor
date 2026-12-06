// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Exposes a refresh operation for a view model's localized presentation state.
    /// </summary>
    internal interface ILocalizedViewModel
    {
        #region Public

        /// <summary>
        /// Updates localized presentation state using the current application culture.
        /// </summary>
        void RefreshLocalization();

        #endregion
    }
}
