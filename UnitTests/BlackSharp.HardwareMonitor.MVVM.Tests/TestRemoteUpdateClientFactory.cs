// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Tests
{
    /// <summary>
    /// Supplies a scripted remote-update client and counts requests to create it.
    /// </summary>
    internal sealed class TestRemoteUpdateClientFactory : IRemoteUpdateClientFactory
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="TestRemoteUpdateClientFactory"/> class.
        /// </summary>
        /// <param name="client">The client returned for every target.</param>
        public TestRemoteUpdateClientFactory(TestRemoteUpdateClient client)
        {
            Client = client ?? throw new ArgumentNullException(nameof(client));
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the client returned by the factory.
        /// </summary>
        public TestRemoteUpdateClient Client { get; }

        /// <summary>
        /// Gets the number of client creation requests.
        /// </summary>
        public int CreateCount { get; private set; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public IRemoteUpdateClient Create(HardwareMonitorConnectionOptions connectionOptions)
        {
            ++CreateCount;

            return Client;
        }

        #endregion
    }
}
