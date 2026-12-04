// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.StreamDeck.Connections
{
    /// <summary>
    /// Creates clients for Stream Deck service subscriptions.
    /// </summary>
    internal interface IConnectionClientFactory
    {
        #region Public

        /// <summary>
        /// Creates a client that supports hardware snapshots and sensor warning rules.
        /// </summary>
        /// <param name="connectionOptions">The transport and authentication settings.</param>
        /// <param name="subscriptionOptions">The hardware update settings.</param>
        /// <returns>The client for the session to dispose.</returns>
        IHardwareMonitorSensorWarningClient Create(
            HardwareMonitorConnectionOptions connectionOptions,
            HardwareMonitorSubscriptionOptions subscriptionOptions);

        #endregion
    }
}
