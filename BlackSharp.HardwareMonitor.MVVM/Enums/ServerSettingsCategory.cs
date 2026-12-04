// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Enums
{
    /// <summary>
    /// Defines the server setting categories available in the connection window.
    /// </summary>
    public enum ServerSettingsCategory
    {
        /// <summary>
        /// Shows the general server settings.
        /// </summary>
        General,

        /// <summary>
        /// Shows the service's sensor-history recording settings.
        /// </summary>
        SensorHistory,

        /// <summary>
        /// Shows service, driver and hardware diagnostic settings.
        /// </summary>
        Diagnostics,

        /// <summary>
        /// Shows which service operations clients may perform.
        /// </summary>
        ServicePermissions,

        /// <summary>
        /// Shows the server network settings.
        /// </summary>
        Network,

        /// <summary>
        /// Shows the server credential settings.
        /// </summary>
        Credentials,
    }
}
