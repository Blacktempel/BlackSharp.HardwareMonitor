// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Defines the contract for connection dialog service operations.
    /// </summary>
    public interface IConnectionDialogService
    {
        #region Public

        /// <summary>
        /// Processes show async for the connection dialog service component.
        /// </summary>
        /// <param name="profile">The hardware or device profile that controls interpretation of the data.</param>
        /// <param name="isNew">The is new used by the operation.</param>
        /// <param name="session">The session used by the operation.</param>
        /// <param name="clientFactory">Creates the temporary client for testing the edited profile.</param>
        /// <returns>The value produced by show async.</returns>
        Task<HardwareMonitorConnectionProfile> ShowAsync(
            HardwareMonitorConnectionProfile profile,
            bool isNew,
            HardwareMonitorSessionViewModel session,
            IHardwareMonitorClientFactory clientFactory);

        #endregion
    }
}
