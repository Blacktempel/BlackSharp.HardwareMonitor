// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Connections;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Connections
{
    /// <summary>
    /// Returns the appropriate in-memory connection client and captures the options supplied by the caller.
    /// </summary>
    internal sealed class TestConnectionClientFactory : IConnectionClientFactory
    {
        #region Fields

        /// <summary>
        /// Counts requests to create a client.
        /// </summary>
        private int _createCount;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the simulated local client.
        /// </summary>
        internal TestSensorWarningClient LocalClient { get; } = new();

        /// <summary>
        /// Gets the simulated remote client.
        /// </summary>
        internal TestSensorWarningClient RemoteClient { get; } = new();

        /// <summary>
        /// Gets the settings from the latest client creation request.
        /// </summary>
        internal HardwareMonitorConnectionOptions ConnectionOptions { get; private set; }

        /// <summary>
        /// Gets the subscription settings from the latest client creation request.
        /// </summary>
        internal HardwareMonitorSubscriptionOptions SubscriptionOptions { get; private set; }

        /// <summary>
        /// Gets the number of client creation requests.
        /// </summary>
        internal int CreateCount => Volatile.Read(ref _createCount);

        #endregion

        #region Public

        /// <inheritdoc/>
        public IHardwareMonitorSensorWarningClient Create(
            HardwareMonitorConnectionOptions connectionOptions,
            HardwareMonitorSubscriptionOptions subscriptionOptions)
        {
            ConnectionOptions   = connectionOptions;
            SubscriptionOptions = subscriptionOptions;

            Interlocked.Increment(ref _createCount);

            return connectionOptions.UseLocalTransport ? LocalClient : RemoteClient;
        }

        #endregion
    }
}
