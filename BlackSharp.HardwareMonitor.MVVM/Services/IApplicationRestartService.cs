// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Defines the contract for application restart service operations.
    /// </summary>
    public interface IApplicationRestartService
    {
        #region Public

        /// <summary>
        /// Confirms deletion of local configuration and logs followed by an immediate restart.
        /// </summary>
        /// <returns>Whether the user approved the full reset.</returns>
        Task<bool> ConfirmFullResetAsync();

        /// <summary>
        /// Starts a replacement process that resets local data after this process exits.
        /// </summary>
        /// <returns>Whether the replacement process was started.</returns>
        bool TryRestartForFullReset();

        #endregion
    }
}
