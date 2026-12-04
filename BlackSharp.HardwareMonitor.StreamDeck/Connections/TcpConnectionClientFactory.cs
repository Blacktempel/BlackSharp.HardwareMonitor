// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.Transport;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.StreamDeck.Connections
{
    /// <summary>
    /// Creates production clients for the configured TCP or local IPC transport.
    /// </summary>
    internal sealed class TcpConnectionClientFactory : IConnectionClientFactory
    {
        #region Public

        /// <inheritdoc/>
        public IHardwareMonitorSensorWarningClient Create(
            HardwareMonitorConnectionOptions connectionOptions,
            HardwareMonitorSubscriptionOptions subscriptionOptions)
        {
            return new TcpHardwareMonitorClient(connectionOptions, null, subscriptionOptions);
        }

        #endregion
    }
}
