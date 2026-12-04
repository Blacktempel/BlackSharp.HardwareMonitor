// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Defines the contract for application update service operations.
    /// </summary>
    public interface IApplicationUpdateService
    {
        #region Public

        /// <summary>
        /// Processes check for update async for the application update service component.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by check for update async.</returns>
        Task<ApplicationUpdateResult> CheckForUpdateAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Starts update.
        /// </summary>
        void StartUpdate();

        #endregion
    }
}
