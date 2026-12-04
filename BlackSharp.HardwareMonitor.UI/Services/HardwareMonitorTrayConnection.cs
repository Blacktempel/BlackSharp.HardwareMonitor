// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.Transport;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Opens the tray's authenticated command and read-only status channels.
    /// </summary>
    internal class HardwareMonitorTrayConnection
    {
        #region Internal

        /// <summary>
        /// Opens the local service status channel.
        /// </summary>
        /// <param name="port">The local endpoint identifier.</param>
        /// <param name="cancellationToken">Cancels the connection.</param>
        /// <returns>The connected status stream.</returns>
        internal virtual Task<Stream> ConnectStatusAsync(int port, CancellationToken cancellationToken)
        {
            return HardwareMonitorLocalTransport.ConnectAsync(port, cancellationToken);
        }

        /// <summary>
        /// Creates the client used to inspect service permissions and send authenticated commands.
        /// </summary>
        /// <param name="options">The local service options.</param>
        /// <returns>The authenticated protocol client.</returns>
        internal virtual IConfigurableHardwareMonitorClient CreateClient(HardwareMonitorConnectionOptions options)
        {
            return new TcpHardwareMonitorClient(options, null, new HardwareMonitorSubscriptionOptions());
        }

        #endregion
    }
}
