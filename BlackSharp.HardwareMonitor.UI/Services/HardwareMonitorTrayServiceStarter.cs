// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using System.Diagnostics;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Starts the local service as a standalone process through operating-system elevation.
    /// </summary>
    internal static class HardwareMonitorTrayServiceStarter
    {
        #region Fields

        /// <summary>
        /// Names the Linux PolicyKit launcher.
        /// </summary>
        private const string PolicyKitExecutablePath = "/usr/bin/pkexec";

        #endregion

        #region Public

        /// <summary>
        /// Requests permission to start the standalone local service.
        /// </summary>
        /// <param name="configurationPath">The service configuration to load.</param>
        /// <exception cref="FileNotFoundException">The service or elevation helper is missing.</exception>
        /// <exception cref="InvalidOperationException">The service process could not be started.</exception>
        public static void Start(string configurationPath)
        {
            var startInfo = CreateStartInfo(
                configurationPath,
                AppContext.BaseDirectory,
                PlatformOperatingSystem.IsWindows(),
                PlatformOperatingSystem.IsLinux(),
                PolicyKitExecutablePath);

            var configurationDirectory = Path.GetDirectoryName(Path.GetFullPath(configurationPath));
            Directory.CreateDirectory(HardwareMonitorConfigurationPaths.GetLogDirectory(configurationDirectory));

            using var process = Process.Start(startInfo);

            if (process == null)
            {
                throw new InvalidOperationException("The monitoring service process could not be started.");
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Resolves the service launcher and builds its platform elevation command.
        /// </summary>
        /// <param name="configurationPath">The service configuration to load.</param>
        /// <param name="directory">The directory containing the service.</param>
        /// <param name="isWindows">Whether to use Windows shell elevation.</param>
        /// <param name="isLinux">Whether to use Linux PolicyKit elevation.</param>
        /// <param name="policyKitPath">The path to the PolicyKit launcher.</param>
        /// <returns>The command, arguments, and working directory for the elevated launch.</returns>
        /// <exception cref="FileNotFoundException">The service or the required elevation helper is missing.</exception>
        /// <exception cref="PlatformNotSupportedException">The platform has no supported elevation command.</exception>
        internal static ProcessStartInfo CreateStartInfo(string configurationPath, string directory, bool isWindows, bool isLinux, string policyKitPath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(configurationPath);

            var executableBase = HardwareMonitorUpdateDefaults.ServiceExecutableBaseName;
            var executable     = Path.Combine(directory, executableBase + (isWindows ? ".exe" : string.Empty));
            var assembly       = Path.Combine(directory, executableBase + ".dll");

            var isAssembly = !File.Exists(executable);

            if (isAssembly && !File.Exists(assembly))
            {
                throw new FileNotFoundException("The monitoring service executable was not found.", executable);
            }

            ProcessStartInfo startInfo;

            if (isWindows)
            {
                startInfo = new ProcessStartInfo
                {
                    FileName         = isAssembly ? "dotnet" : executable,
                    Verb             = "runas",
                    UseShellExecute  = true,
                    WindowStyle      = ProcessWindowStyle.Hidden,
                    WorkingDirectory = directory,
                    Arguments        = (isAssembly ? QuoteWindowsArgument(assembly) + " " : string.Empty)
                                     + "--config " + QuoteWindowsArgument(Path.GetFullPath(configurationPath)),
                };
            }
            else if (isLinux)
            {
                if (!File.Exists(policyKitPath))
                {
                    throw new FileNotFoundException("PolicyKit is required to start the monitoring service.", policyKitPath);
                }

                startInfo = new ProcessStartInfo
                {
                    FileName         = policyKitPath,
                    UseShellExecute  = false,
                    WorkingDirectory = directory,
                };

                startInfo.ArgumentList.Add(isAssembly ? "dotnet" : executable);

                if (isAssembly)
                {
                    startInfo.ArgumentList.Add(assembly);
                }

                startInfo.ArgumentList.Add("--config");
                startInfo.ArgumentList.Add(Path.GetFullPath(configurationPath));
            }
            else
            {
                throw new PlatformNotSupportedException("The tray cannot start a local service on this platform.");
            }

            return startInfo;
        }

        #endregion

        #region Private

        /// <summary>
        /// Quotes one Windows command-line argument for the elevated process.
        /// </summary>
        /// <param name="value">The argument value.</param>
        /// <returns>The quoted value.</returns>
        private static string QuoteWindowsArgument(string value)
        {
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        #endregion
    }
}
