// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Storage;
using System.Diagnostics;
using System.Globalization;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Completes a reset of the selected data directory after the previous process has stopped.
    /// </summary>
    internal static class HardwareMonitorFullReset
    {
        #region Fields

        /// <summary>
        /// Marks an internal restart that must clear the previous process' local configuration.
        /// </summary>
        internal const string ResetParentProcessArgument = "--full-reset-parent-process";

        /// <summary>
        /// Limits how long the replacement process waits for the old process to release its files.
        /// </summary>
        private const int ParentExitTimeoutMilliseconds = 30000;

        #endregion

        #region Internal

        /// <summary>
        /// Removes the internal reset arguments before ordinary launch options are parsed.
        /// </summary>
        /// <param name="arguments">The process command-line arguments.</param>
        /// <param name="parentProcessID">The previous process ID, or zero for a regular launch.</param>
        /// <returns>The arguments intended for the normal MOSAIC launch.</returns>
        internal static string[] ConsumeArguments(string[] arguments, out int parentProcessID)
        {
            parentProcessID = 0;

            if (arguments == null
             || arguments.Length == 0
             || !string.Equals(arguments[0], ResetParentProcessArgument, StringComparison.Ordinal))
            {
                return arguments ?? Array.Empty<string>();
            }

            if (arguments.Length < 2
             || !int.TryParse(arguments[1], NumberStyles.None, CultureInfo.InvariantCulture, out parentProcessID)
             || parentProcessID <= 0)
            {
                throw new ArgumentException("The full-reset parent process ID is invalid.", nameof(arguments));
            }

            return arguments.Skip(2).ToArray();
        }

        /// <summary>
        /// Waits for the previous application to stop before deleting its selected data directory.
        /// </summary>
        /// <param name="parentProcessID">The process that requested the reset.</param>
        internal static void Complete(int parentProcessID)
        {
            try
            {
                using var parent = Process.GetProcessById(parentProcessID);

                if (!parent.WaitForExit(ParentExitTimeoutMilliseconds))
                {
                    throw new TimeoutException("The previous MOSAIC process did not exit in time.");
                }
            }
            catch (ArgumentException)
            {
                // The old process has already exited and its ID is no longer present.
            }

            DeleteConfigurationDirectory(
                HardwareMonitorStoragePaths.GetConfigurationDirectory(),
                HardwareMonitorStoragePaths.GetDataDirectory());
        }

        /// <summary>
        /// Deletes an existing configuration directory if it matches the data directory path.
        /// </summary>
        /// <param name="configurationDirectory">The path selected for removal.</param>
        /// <param name="expectedDirectory">The expected application data directory path.</param>
        /// <exception cref="InvalidOperationException">The selected directory differs from the expected path or is a link.</exception>
        internal static void DeleteConfigurationDirectory(string configurationDirectory, string expectedDirectory)
        {
            configurationDirectory = Path.GetFullPath(configurationDirectory);
            expectedDirectory      = Path.GetFullPath(expectedDirectory);

            if (!string.Equals(
                    configurationDirectory,
                    expectedDirectory,
                    PlatformOperatingSystem.IsWindows()
                        ? StringComparison.OrdinalIgnoreCase
                        : StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The configuration directory is outside the application data location.");
            }

            if (!Directory.Exists(configurationDirectory))
            {
                return;
            }

            if ((File.GetAttributes(configurationDirectory) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException("The configuration directory is a link.");
            }

            Directory.Delete(configurationDirectory, true);
        }

        #endregion
    }
}
