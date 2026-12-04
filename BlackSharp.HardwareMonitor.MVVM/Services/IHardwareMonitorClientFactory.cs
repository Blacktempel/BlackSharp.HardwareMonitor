// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Defines the contract for hardware monitor client operations.
    /// </summary>
    public interface IHardwareMonitorClientFactory
    {
        #region Public

        /// <summary>
        /// Processes create for the hardware monitor client component.
        /// </summary>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <param name="subscriptionOptions">The subscription options used by the operation.</param>
        /// <returns>The value produced by create.</returns>
        IConfigurableHardwareMonitorClient Create(
            HardwareMonitorConnectionOptions connectionOptions,
            HardwareMonitorSubscriptionOptions subscriptionOptions);

        #endregion
    }
}
