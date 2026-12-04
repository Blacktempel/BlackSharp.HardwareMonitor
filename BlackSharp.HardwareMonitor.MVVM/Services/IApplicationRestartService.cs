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
        /// Processes confirm restart async for the application restart service component.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        Task<bool> ConfirmRestartAsync();

        /// <summary>
        /// Confirms deletion of local configuration and logs followed by an immediate restart.
        /// </summary>
        /// <returns>Whether the user approved the full reset.</returns>
        Task<bool> ConfirmFullResetAsync();

        /// <summary>
        /// Attempts to restart.
        /// </summary>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        bool TryRestart();

        /// <summary>
        /// Starts a replacement process that resets local data after this process exits.
        /// </summary>
        /// <returns>Whether the replacement process was started.</returns>
        bool TryRestartForFullReset();

        #endregion
    }
}
