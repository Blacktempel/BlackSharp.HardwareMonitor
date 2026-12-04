// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using System.Diagnostics;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Opens the currently selected MOSAIC data directory in the desktop file manager.
    /// </summary>
    public sealed class AvaloniaSettingsDirectoryService : ISettingsDirectoryService
    {
        #region Constructor

        /// <summary>
        /// Initializes the folder launcher with the data directory used by the current process.
        /// </summary>
        /// <param name="configurationDirectory">The active application data directory.</param>
        public AvaloniaSettingsDirectoryService(string configurationDirectory)
        {
            _configurationDirectory = Path.GetFullPath(configurationDirectory);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the data directory selected when this application process started.
        /// </summary>
        private readonly string _configurationDirectory;

        #endregion

        #region Public

        /// <inheritdoc/>
        public bool TryOpen()
        {
            try
            {
                Directory.CreateDirectory(_configurationDirectory);

                var isWindows = PlatformOperatingSystem.IsWindows();

                var startInfo = isWindows
                    ? new ProcessStartInfo(_configurationDirectory) { UseShellExecute = true }
                    : new ProcessStartInfo("xdg-open"            ) { UseShellExecute = false, CreateNoWindow = true };

                if (!isWindows)
                {
                    startInfo.ArgumentList.Add(_configurationDirectory);
                }

                using var process = Process.Start(startInfo);

                // The Windows shell can reuse an existing Explorer process and return null after opening the folder.
                return isWindows || process != null;
            }
            catch
            {
                return false;
            }
        }

        #endregion
    }
}
