// SPDX-License-Identifier: MPL-2.0

using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Contracts.Updates
{
    /// <summary>
    /// Defines the update identity and executable names of BlackSharp Hardware Monitor.
    /// </summary>
    public static class HardwareMonitorUpdateDefaults
    {
        #region Fields

        /// <summary>Gets the base name of the application executable.</summary>
        public const string ApplicationExecutableBaseName = "MOSAIC";

        /// <summary>Gets the base name of the application assembly.</summary>
        public const string ApplicationAssemblyBaseName = "BlackSharp.HardwareMonitor";

        /// <summary>Gets the managed application assembly name.</summary>
        public const string ApplicationAssemblyName = ApplicationAssemblyBaseName + ".dll";

        /// <summary>Gets the product token stored in update packages.</summary>
        public const string ProductToken = ApplicationAssemblyBaseName;

        /// <summary>Gets the source repository name used for application updates.</summary>
        public const string RepositoryName = "BlackSharp.HardwareMonitor";

        /// <summary>Gets the source repository owner used for application updates.</summary>
        public const string RepositoryOwner = "Blacktempel";

        /// <summary>Gets the temporary directory name used for downloaded application updates.</summary>
        public const string UpdateDownloadDirectoryName = ApplicationAssemblyBaseName + ".Downloads";

        /// <summary>Gets the base name of the service executable.</summary>
        public const string ServiceExecutableBaseName = ApplicationAssemblyBaseName + ".Service";

        /// <summary>Gets the managed service assembly name.</summary>
        public const string ServiceAssemblyName = ServiceExecutableBaseName + ".dll";

        /// <summary>Gets the base name of the updater executable.</summary>
        public const string UpdaterExecutableBaseName = ApplicationAssemblyBaseName + ".Updater";

        /// <summary>Gets the managed updater assembly name.</summary>
        public const string UpdaterAssemblyName = UpdaterExecutableBaseName + ".dll";

        /// <summary>Gets the base name of the tray companion executable.</summary>
        public const string TrayExecutableBaseName = ApplicationAssemblyBaseName + ".Tray";

        /// <summary>Gets the managed tray companion assembly name.</summary>
        public const string TrayAssemblyName = TrayExecutableBaseName + ".dll";

        /// <summary>Gets the temporary directory name used for updater self-copies.</summary>
        public const string UpdaterTemporaryDirectoryName = UpdaterExecutableBaseName;

        #endregion

        #region Properties

        /// <summary>Gets the platform-specific application executable name.</summary>
        public static string ApplicationExecutableName =>
            GetPlatformExecutableName(ApplicationExecutableBaseName + ".exe");

        /// <summary>Gets the platform-specific service executable name.</summary>
        public static string ServiceExecutableName =>
            GetPlatformExecutableName(ServiceExecutableBaseName + ".exe");

        /// <summary>Gets the platform-specific updater executable name.</summary>
        public static string UpdaterExecutableName =>
            GetPlatformExecutableName(UpdaterExecutableBaseName + ".exe");

        /// <summary>Gets the platform-specific tray companion executable name.</summary>
        public static string TrayExecutableName =>
            GetPlatformExecutableName(TrayExecutableBaseName + ".exe");

        #endregion

        #region Private

        /// <summary>
        /// Retrieves platform executable name.
        /// </summary>
        /// <param name="windowsExecutableName">The Windows executable name used by the operation.</param>
        /// <returns>The requested platform executable name.</returns>
        private static string GetPlatformExecutableName(string windowsExecutableName)
        {
            return PlatformOperatingSystem.IsWindows()
                 ? windowsExecutableName
                 : Path.GetFileNameWithoutExtension(windowsExecutableName);
        }

        #endregion
    }
}
