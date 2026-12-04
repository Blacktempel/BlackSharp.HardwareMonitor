// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Discards connection option writes while the application is running in import-only mode.
    /// </summary>
    internal sealed class NullHardwareMonitorConnectionOptionsStore : IHardwareMonitorConnectionOptionsStore
    {
        #region Properties

        /// <summary>
        /// Gets the shared stateless instance.
        /// </summary>
        public static NullHardwareMonitorConnectionOptionsStore Instance { get; } = new();

        #endregion

        #region Public

        /// <inheritdoc/>
        public void SaveConnectionOptions(HardwareMonitorConnectionOptions connectionOptions)
        {
        }

        #endregion
    }
}
