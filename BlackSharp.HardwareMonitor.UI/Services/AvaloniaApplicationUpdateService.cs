// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.CommandLine;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases;
using System.Diagnostics;
using System.Reflection;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Provides the avalonia application update service implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class AvaloniaApplicationUpdateService : IApplicationUpdateService
    {
        #region Constructor

        /// <summary>
        /// Uses the deployed application's version and release endpoint.
        /// </summary>
        public AvaloniaApplicationUpdateService()
            : this(null, GetCurrentVersion())
        {
        }

        /// <summary>
        /// Checks releases through the supplied client.
        /// </summary>
        /// <param name="releaseClient">The caller-owned GitHub client, or null to create a client per check.</param>
        /// <param name="currentVersion">The installed application version.</param>
        internal AvaloniaApplicationUpdateService(GitHubReleaseClient releaseClient, Version currentVersion)
        {
            _releaseClient  = releaseClient;
            _currentVersion = currentVersion;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Supplies release data when the caller provides a client.
        /// </summary>
        private readonly GitHubReleaseClient _releaseClient;

        /// <summary>
        /// Stores the installed version compared with the latest release.
        /// </summary>
        private readonly Version _currentVersion;

        #endregion

        #region Public

        /// <inheritdoc/>
        public async Task<ApplicationUpdateResult> CheckForUpdateAsync(CancellationToken cancellationToken)
        {
            using var updater = new GitHubReleaseUpdater(
                HardwareMonitorUpdateDefaults.RepositoryOwner,
                HardwareMonitorUpdateDefaults.RepositoryName,
                _releaseClient,
                productToken: HardwareMonitorUpdateDefaults.ProductToken);

            var result = await updater
                .CheckForUpdateAsync(_currentVersion, cancellationToken)
                .ConfigureAwait(false);

            // Checking does not launch the updater; return enough metadata for the UI to ask for user confirmation.
            if (!result.IsUpdateAvailable)
            {
                return new ApplicationUpdateResult(false, LanguageResources.NoUpdateAvailable)
                {
                    IsUpdateAvailable = false,
                    AvailableVersion  = result.LatestVersion,
                };
            }

            return new ApplicationUpdateResult(false, LanguageResources.RemoteUpdateAvailableStatus)
            {
                IsUpdateAvailable = true,
                AvailableVersion  = result.LatestVersion,
                ReleaseNotes      = result.ReleaseNotes,
            };
        }

        /// <inheritdoc/>
        public void StartUpdate()
        {
            var startInfo = BuildUpdaterStartInfo(
                AppContext.BaseDirectory,
                Environment.ProcessPath,
                Environment.ProcessId,
                Culture.GetCurrent().Name);

            using var process = Process.Start(startInfo);
        }

        #endregion

        #region Internal

        /// <summary>
        /// Prepares the updater command for the files installed in the application directory.
        /// </summary>
        /// <param name="baseDirectory">The directory containing MOSAIC and the updater.</param>
        /// <param name="processPath">The executable of the calling process.</param>
        /// <param name="processID">The calling process identifier.</param>
        /// <param name="language">The language passed to the updater.</param>
        /// <returns>The executable and arguments for the updater.</returns>
        /// <exception cref="FileNotFoundException">The application or updater executable is missing.</exception>
        internal static ProcessStartInfo BuildUpdaterStartInfo(string baseDirectory, string processPath, int processID, string language)
        {
            var updaterExecutablePath = Path.Combine(baseDirectory, HardwareMonitorUpdateDefaults.UpdaterExecutableName);
            var updaterAssemblyPath   = Path.Combine(baseDirectory, HardwareMonitorUpdateDefaults.UpdaterAssemblyName);

            ProcessStartInfo startInfo;

            // Prefer the native app host, but support framework-dependent deployments through dotnet.
            if (File.Exists(updaterExecutablePath))
            {
                startInfo = new ProcessStartInfo
                {
                    FileName         = updaterExecutablePath,
                    UseShellExecute  = true,
                    WorkingDirectory = baseDirectory,
                };
            }
            else if (File.Exists(updaterAssemblyPath))
            {
                startInfo = new ProcessStartInfo
                {
                    FileName         = "dotnet",
                    UseShellExecute  = true,
                    WorkingDirectory = baseDirectory,
                };

                startInfo.ArgumentList.Add(updaterAssemblyPath);
            }
            else
            {
                throw new FileNotFoundException("Updater executable was not found.", updaterExecutablePath);
            }

            // Supply the calling application path, process ID, language and update flag.
            startInfo.ArgumentList.Add($"{UpdateCommandLine.CallingApplicationArg}={GetCurrentApplicationPath(baseDirectory, processPath)}");
            startInfo.ArgumentList.Add($"{UpdateCommandLine.CallingProcessIDArg}={processID}");
            startInfo.ArgumentList.Add($"{UpdateCommandLine.LanguageArg}={language}");
            startInfo.ArgumentList.Add(UpdateCommandLine.StartUpdateArg);

            return startInfo;
        }

        #endregion

        #region Private

        /// <summary>
        /// Reads the version from the application entry assembly.
        /// </summary>
        /// <returns>The installed application version.</returns>
        private static Version GetCurrentVersion()
        {
            return Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0, 0);
        }

        /// <summary>
        /// Selects the MOSAIC executable or assembly inside the installation directory.
        /// </summary>
        /// <param name="directory">The application directory.</param>
        /// <param name="processPath">The calling process executable.</param>
        /// <returns>The path passed to the updater.</returns>
        private static string GetCurrentApplicationPath(string directory, string processPath)
        {
            if (!string.IsNullOrWhiteSpace(processPath) && PathUtilities.IsUnderDirectory(processPath, directory))
            {
                return processPath;
            }

            var executablePath = Path.Combine(directory, HardwareMonitorUpdateDefaults.ApplicationExecutableName);

            if (File.Exists(executablePath))
            {
                return executablePath;
            }

            var assemblyPath = Path.Combine(directory, HardwareMonitorUpdateDefaults.ApplicationAssemblyName);

            if (File.Exists(assemblyPath))
            {
                return assemblyPath;
            }

            throw new FileNotFoundException("Current application executable was not found.", executablePath);
        }

        #endregion
    }
}
