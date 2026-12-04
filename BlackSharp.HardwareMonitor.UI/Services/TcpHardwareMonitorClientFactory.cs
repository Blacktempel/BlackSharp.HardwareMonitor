// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Client.Transport;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Creates tcp hardware monitor client instances from the available platform data.
    /// </summary>
    public sealed class TcpHardwareMonitorClientFactory : IHardwareMonitorClientFactory
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="TcpHardwareMonitorClientFactory"/> class.
        /// </summary>
        /// <param name="localServiceManager">The local service manager used by the operation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="localServiceManager"/> is <see langword="null"/>.
        /// </exception>
        public TcpHardwareMonitorClientFactory(HardwareMonitorLocalServiceManager localServiceManager)
        {
            _localServiceManager = localServiceManager ?? throw new ArgumentNullException(nameof(localServiceManager));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the local service manager state associated with this instance.
        /// </summary>
        private readonly HardwareMonitorLocalServiceManager _localServiceManager;

        #endregion

        #region Public

        /// <inheritdoc/>
        public IConfigurableHardwareMonitorClient Create(
            HardwareMonitorConnectionOptions connectionOptions,
            HardwareMonitorSubscriptionOptions subscriptionOptions)
        {
            return new TcpHardwareMonitorClient(connectionOptions, _localServiceManager, subscriptionOptions);
        }

        #endregion
    }
}
