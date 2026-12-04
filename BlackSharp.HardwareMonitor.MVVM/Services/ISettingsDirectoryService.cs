// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Opens the local BlackSharp directory containing settings and logs.
    /// </summary>
    public interface ISettingsDirectoryService
    {
        #region Public

        /// <summary>
        /// Attempts to display the directory in the operating system's file manager.
        /// </summary>
        /// <returns>Whether the file manager was started successfully.</returns>
        bool TryOpen();

        #endregion
    }
}
