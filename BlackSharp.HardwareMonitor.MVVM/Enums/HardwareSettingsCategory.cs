// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Enums
{
    /// <summary>
    /// Defines the hardware setting categories available in the connection window.
    /// </summary>
    public enum HardwareSettingsCategory
    {
        /// <summary>
        /// Shows hardware category selection and update intervals.
        /// </summary>
        HardwareCategories,

        /// <summary>
        /// Shows the general sensor settings.
        /// </summary>
        Sensors,

        /// <summary>
        /// Shows the memory settings.
        /// </summary>
        Memory,

        /// <summary>
        /// Shows the storage settings.
        /// </summary>
        Storage,

        /// <summary>
        /// Shows optional display hardware settings.
        /// </summary>
        Display,

        /// <summary>
        /// Shows the network sensor settings.
        /// </summary>
        Network,
    }
}
