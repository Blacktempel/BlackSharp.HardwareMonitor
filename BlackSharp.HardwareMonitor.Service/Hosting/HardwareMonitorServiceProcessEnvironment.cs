// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using System.Diagnostics;
using LinuxLibC = BlackSharp.HardwareMonitor.Service.Interop.Linux.Native.LibC;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Service.Hosting
{
    /// <summary>
    /// Supplies process settings and composes the native runtime for a service instance.
    /// </summary>
    internal class HardwareMonitorServiceProcessEnvironment
    {
        #region Properties

        /// <summary>
        /// Gets whether a debugger is attached to the process.
        /// </summary>
        internal virtual bool IsDebuggerAttached => Debugger.IsAttached;

        #endregion

        #region Internal

        /// <summary>
        /// Gets the service configuration path in the default application directory.
        /// </summary>
        /// <returns>The default service settings file path.</returns>
        internal virtual string GetConfigurationPath()
        {
            return HardwareMonitorConfigurationPaths.GetServiceSettingsPath(
                HardwareMonitorStoragePaths.GetConfigurationDirectory());
        }

        /// <summary>
        /// Applies the Linux file creation mask and resolves the service log directory.
        /// </summary>
        /// <param name="configurationDirectory">The directory containing the service configuration.</param>
        /// <returns>The directory path to use for startup diagnostics.</returns>
        internal virtual string PrepareLogDirectory(string configurationDirectory)
        {
            if (PlatformOperatingSystem.IsLinux())
            {
                const uint nonOwnerWriteMask = 0x12; // 0022

                var previousMask = LinuxLibC.SetFileCreationMask(nonOwnerWriteMask);
                LinuxLibC.SetFileCreationMask(previousMask | nonOwnerWriteMask);
            }

            return HardwareMonitorConfigurationPaths.GetServiceLogDirectory(configurationDirectory);
        }

        /// <summary>
        /// Creates a file logger that includes informational startup diagnostics.
        /// </summary>
        /// <param name="path">The startup log file path.</param>
        /// <returns>The logger that writes startup diagnostics to the file.</returns>
        internal virtual ILogger CreateLogger(string path)
        {
            return new Logger(path, LogLevel.Info);
        }

        /// <summary>
        /// Publishes the local account identifier for the service's child processes.
        /// </summary>
        /// <param name="name">The environment variable for the account identifier.</param>
        /// <param name="account">The Windows SID or Linux UID.</param>
        internal virtual void PublishLocalClient(string name, string account)
        {
            Environment.SetEnvironmentVariable(name, account);
        }

        /// <summary>
        /// Composes a runtime for the authorized local account.
        /// </summary>
        /// <param name="localClient">The Windows SID or Linux UID.</param>
        /// <param name="logger">The startup logger.</param>
        /// <returns>The composed service runtime.</returns>
        internal virtual IHardwareMonitorServiceRuntime CreateRuntime(string localClient, ILogger logger)
        {
            return new HardwareMonitorServiceRuntime(localClient, logger);
        }

        #endregion
    }
}
