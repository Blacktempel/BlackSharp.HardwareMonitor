// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Defines the contract for hardware monitor connection options store operations.
    /// </summary>
    public interface IHardwareMonitorConnectionOptionsStore
    {
        #region Public

        /// <summary>
        /// Saves connection options.
        /// </summary>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        void SaveConnectionOptions(HardwareMonitorConnectionOptions connectionOptions);

        #endregion
    }
}
