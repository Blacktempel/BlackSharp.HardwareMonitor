// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Service.Hosting;
using BlackSharp.Platform.Startup.Models;
using System.Diagnostics;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.Service.Startup
{
    /// <summary>
    /// Configures boot-time startup for this service using the shared platform registration package.
    /// </summary>
    internal sealed class HardwareMonitorServiceStartupRegistration :
        IHardwareMonitorServiceStartupPriorityRegistration
    {
        #region Constructor

        /// <summary>
        /// Stores the account identifier for the service startup command.
        /// </summary>
        /// <param name="localClient">The authorized Windows SID or Linux UID.</param>
        /// <param name="platform">The deployment security and boot registration operations.</param>
        internal HardwareMonitorServiceStartupRegistration(string localClient, HardwareMonitorServiceStartupPlatform platform = null)
        {
            _localClient = localClient;
            _platform    = platform ?? new HardwareMonitorServiceStartupPlatform();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Identifies the privileged Windows boot task.
        /// </summary>
        private const string WindowsTaskName = "BlackSharp Hardware Monitor Service";

        /// <summary>
        /// Identifies the privileged Linux systemd service unit.
        /// </summary>
        private const string LinuxUnitName = "blacksharp-hardware-monitor.service";

        /// <summary>
        /// The SID or UID passed in the startup command.
        /// </summary>
        private readonly string _localClient;

        /// <summary>
        /// Supplies deployment paths and boot registration for the current platform.
        /// </summary>
        private readonly HardwareMonitorServiceStartupPlatform _platform;

        #endregion

        #region Public

        /// <inheritdoc/>
        public void SetEnabled(bool enabled, string configurationPath)
        {
            SetEnabled(enabled, configurationPath, HardwareMonitorServiceStartupPriority.Normal);
        }

        /// <inheritdoc/>
        public void SetEnabled(bool enabled, string configurationPath, HardwareMonitorServiceStartupPriority priority)
        {
            if (_platform.IsWindows)
            {
                var taskPriority = priority switch
                {
                    HardwareMonitorServiceStartupPriority.Low  => ProcessPriorityClass.BelowNormal,
                    HardwareMonitorServiceStartupPriority.High => ProcessPriorityClass.AboveNormal,
                    _                                          => ProcessPriorityClass.Normal,
                };

                _platform.SetWindowsBootTask(
                    WindowsTaskName,
                    LanguageResources.StartWithOperatingSystemToolTip,
                    enabled ? CreateStartupCommand(configurationPath) : null,
                    enabled,
                    taskPriority);

                return;
            }

            if (_platform.IsLinux)
            {
                var nice = priority switch
                {
                    HardwareMonitorServiceStartupPriority.Low  => 5,
                    HardwareMonitorServiceStartupPriority.High => -5,
                    _                                          => 0,
                };

                _platform.SetLinuxBootUnit(
                    LinuxUnitName,
                    LanguageResources.StartWithOperatingSystemToolTip,
                    enabled ? CreateStartupCommand(configurationPath) : null,
                    enabled,
                    nice);

                return;
            }

            if (enabled)
            {
                throw new PlatformNotSupportedException(
                    "Starting the hardware monitor service with the operating system is supported only on Windows and Linux.");
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Builds the boot command for an app host or the dotnet host.
        /// </summary>
        /// <param name="processPath">The service process executable.</param>
        /// <param name="baseDirectory">The deployment directory.</param>
        /// <param name="managedAssemblyName">The managed entry assembly name.</param>
        /// <param name="configurationPath">The configuration file supplied to the privileged startup command.</param>
        /// <param name="localClient">The authorized local account identifier.</param>
        /// <param name="applicationPath">Receives the executable or managed application path.</param>
        /// <returns>The executable, arguments and working directory.</returns>
        internal static StartupCommand BuildStartupCommand(
            string processPath,
            string baseDirectory,
            string managedAssemblyName,
            string configurationPath,
            string localClient,
            out string applicationPath)
        {
            if (string.IsNullOrWhiteSpace(configurationPath))
            {
                throw new ArgumentException("A service configuration path is required for operating-system startup.", nameof(configurationPath));
            }

            if (string.IsNullOrWhiteSpace(processPath))
            {
                throw new InvalidOperationException("The current service executable path is unavailable.");
            }

            processPath       = Path.GetFullPath(processPath);
            configurationPath = Path.GetFullPath(configurationPath);

            var arguments   = new List<string>();
            applicationPath = processPath;

            if (string.Equals(Path.GetFileNameWithoutExtension(processPath), "dotnet", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(managedAssemblyName))
                {
                    throw new InvalidOperationException("The managed service entry assembly path is unavailable.");
                }

                applicationPath = Path.GetFullPath(Path.Combine(baseDirectory, managedAssemblyName + ".dll"));

                arguments.Add(applicationPath);
            }

            arguments.Add("--config");
            arguments.Add(configurationPath);
            arguments.Add(Program.LocalClientArgumentName);
            arguments.Add(localClient);

            return new StartupCommand(
                processPath,
                arguments,
                Path.GetDirectoryName(applicationPath) ?? baseDirectory);
        }

        #endregion

        #region Private

        /// <summary>
        /// Rejects writable dependencies and link-based directories.
        /// </summary>
        /// <param name="directoryPath">The deployment directory whose files and descendants must be protected.</param>
        /// <exception cref="UnauthorizedAccessException">A deployment entry is linked or writable by an unprivileged account.</exception>
        private void ValidateDeploymentDirectory(string directoryPath)
        {
            _platform.ValidateDirectory(directoryPath);

            // Validate all files and subdirectories.
            foreach (var entry in Directory.EnumerateFileSystemEntries(directoryPath))
            {
                var attributes = File.GetAttributes(entry);

                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    throw new UnauthorizedAccessException("Privileged startup cannot use linked deployment files or directories: '" + entry + "'.");
                }

                if ((attributes & FileAttributes.Directory) != 0)
                {
                    ValidateDeploymentDirectory(entry);
                }
                else
                {
                    _platform.ValidateFile(entry);
                }
            }
        }

        /// <summary>
        /// Validates the deployment and builds the boot command for the current executable.
        /// </summary>
        /// <param name="configurationPath">The service configuration file.</param>
        /// <returns>The startup command for the protected executable and configuration.</returns>
        /// <exception cref="UnauthorizedAccessException">The executable or deployment is not protected.</exception>
        private StartupCommand CreateStartupCommand(string configurationPath)
        {
            var command = BuildStartupCommand(
                _platform.ProcessPath,
                _platform.ProgramDirectory,
                _platform.ManagedAssemblyName,
                configurationPath,
                _localClient,
                out var applicationPath);

            // Boot runs as SYSTEM/root. Validate the complete deployment, including managed/native dependencies.
            _platform.ValidateFile(command.ExecutablePath);
            ValidateDeploymentDirectory(_platform.ProgramDirectory);

            _platform.ValidateFile(applicationPath);
            _platform.ValidateFile(configurationPath);

            return command;
        }

        #endregion
    }
}
