// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Client.Transport;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Creates tcp remote update client instances from the available platform data.
    /// </summary>
    public sealed class TcpRemoteUpdateClientFactory : IRemoteUpdateClientFactory
    {
        #region Public

        /// <inheritdoc/>
        public IRemoteUpdateClient Create(HardwareMonitorConnectionOptions connectionOptions)
        {
            return new TcpRemoteUpdateClient(connectionOptions);
        }

        #endregion
    }
}
