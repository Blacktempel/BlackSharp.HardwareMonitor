// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Updater.ViewModels;

namespace BlackSharp.HardwareMonitor.Updater.MockData
{
    /// <summary>
    /// Provides the updater design data implementation used by the hardware monitoring system.
    /// </summary>
    public static class UpdaterDesignData
    {
        #region Properties

        /// <summary>
        /// Gets the window.
        /// </summary>
        public static UpdaterWindowViewModel Window { get; } = new(Array.Empty<string>());

        #endregion
    }
}
