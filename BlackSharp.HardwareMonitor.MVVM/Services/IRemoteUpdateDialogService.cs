// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Defines the contract for remote update dialog service operations.
    /// </summary>
    public interface IRemoteUpdateDialogService
    {
        #region Public

        /// <summary>
        /// Processes show async for the remote update dialog service component.
        /// </summary>
        /// <param name="targets">The targets used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by show async.</returns>
        Task ShowAsync(IReadOnlyList<RemoteUpdateTarget> targets, CancellationToken cancellationToken);

        #endregion
    }
}
