// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.Updater.Services
{
    /// <summary>
    /// Defines the supported updater launch mode values.
    /// </summary>
    internal enum UpdaterLaunchMode
    {
        /// <summary>
        /// Identifies the manual updater launch mode option.
        /// </summary>
        Manual,

        /// <summary>
        /// Identifies the start update updater launch mode option.
        /// </summary>
        StartUpdate,

        /// <summary>
        /// Identifies the start self update updater launch mode option.
        /// </summary>
        StartSelfUpdate,

        /// <summary>
        /// Identifies the start remote update updater launch mode option.
        /// </summary>
        StartRemoteUpdate,
    }
}
