// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.Contracts.Storage
{
    /// <summary>
    /// Selects the data directory shared by the MOSAIC application, service, tray and updater.
    /// </summary>
    public static class HardwareMonitorStoragePaths
    {
        #region Fields

        /// <summary>
        /// Names the data directory beside the application binaries.
        /// </summary>
        public const string DataDirectoryName = "HardwareMonitor";

        #endregion

        #region Public

        /// <summary>
        /// Gets the data directory for an application installation.
        /// </summary>
        /// <param name="applicationDirectory">The installation directory, or the current application directory.</param>
        /// <returns>The absolute data directory.</returns>
        public static string GetDataDirectory(string applicationDirectory = null)
        {
            return Path.Combine(Path.GetFullPath(applicationDirectory ?? AppContext.BaseDirectory), DataDirectoryName);
        }

        /// <summary>
        /// Gets the application data directory for an installation.
        /// </summary>
        /// <param name="applicationDirectory">The installation directory, or the current application directory.</param>
        /// <returns>The absolute application data directory.</returns>
        public static string GetConfigurationDirectory(string applicationDirectory = null)
        {
            return GetDataDirectory(applicationDirectory);
        }

        /// <summary>
        /// Tests application-data directory write access by creating a temporary file.
        /// </summary>
        /// <param name="error">The failure that prevented a write, if any.</param>
        /// <param name="applicationDirectory">The installation directory, or the current application directory.</param>
        /// <returns><see langword="true"/> when a temporary file could be created.</returns>
        public static bool TryCheckWriteAccess(out Exception error, string applicationDirectory = null)
        {
            error = null;

            try
            {
                var directory = GetConfigurationDirectory(applicationDirectory);

                Directory.CreateDirectory(directory);

                var probePath = Path.Combine(directory, ".write-test-" + Guid.NewGuid().ToString("N"));

                using (new FileStream(probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
                {
                }

                return true;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                error = ex;

                return false;
            }
        }

        #endregion
    }
}
