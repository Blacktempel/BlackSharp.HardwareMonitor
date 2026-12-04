// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Defines the contract for remote update client operations.
    /// </summary>
    public interface IRemoteUpdateClientFactory
    {
        #region Public

        /// <summary>
        /// Processes create for the remote update client component.
        /// </summary>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <returns>The value produced by create.</returns>
        IRemoteUpdateClient Create(HardwareMonitorConnectionOptions connectionOptions);

        #endregion
    }
}
