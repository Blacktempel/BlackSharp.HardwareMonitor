// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Security;
using BlackSharp.Platform.Startup.Models;
using BlackSharp.Platform.Startup.Platform.Linux;
using BlackSharp.Platform.Startup.Platform.Windows;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Service.Startup
{
    /// <summary>
    /// Supplies deployment paths and the operating-system boot registrars.
    /// </summary>
    internal class HardwareMonitorServiceStartupPlatform
    {
        #region Properties

        /// <summary>
        /// Gets whether the platform provides Windows task registration.
        /// </summary>
        internal virtual bool IsWindows => PlatformOperatingSystem.IsWindows();

        /// <summary>
        /// Gets whether the platform provides Linux systemd registration.
        /// </summary>
        internal virtual bool IsLinux => PlatformOperatingSystem.IsLinux();

        /// <summary>
        /// Gets the path of the current process executable.
        /// </summary>
        internal virtual string ProcessPath => Environment.ProcessPath;

        /// <summary>
        /// Gets the directory containing the service files.
        /// </summary>
        internal virtual string ProgramDirectory => AppContext.BaseDirectory;

        /// <summary>
        /// Gets the managed entry assembly name.
        /// </summary>
        internal virtual string ManagedAssemblyName => Assembly.GetEntryAssembly()?.GetName().Name;

        #endregion

        #region Internal

        /// <summary>
        /// Requires a protected regular deployment file.
        /// </summary>
        /// <param name="path">The file to validate.</param>
        internal virtual void ValidateFile(string path)
        {
            TrustedExecutablePath.EnsureTrusted(path);
        }

        /// <summary>
        /// Requires a protected deployment directory.
        /// </summary>
        /// <param name="path">The directory to validate.</param>
        internal virtual void ValidateDirectory(string path)
        {
            TrustedExecutablePath.EnsureTrustedDirectory(path);
        }

        /// <summary>
        /// Applies a Windows boot task registration.
        /// </summary>
        /// <param name="name">The boot task name.</param>
        /// <param name="description">The boot task description.</param>
        /// <param name="command">The service command, or null when removing the task.</param>
        /// <param name="enabled">Whether to enable the task.</param>
        /// <param name="taskPriority">The process priority class for the boot task.</param>
        [ExcludeFromCodeCoverage]
        internal virtual void SetWindowsBootTask(
            string name, string description, StartupCommand command, bool enabled, ProcessPriorityClass taskPriority)
        {
            WindowsTaskStartupRegistration.SetBootTaskEnabled(name, description, command, enabled, taskPriority);
        }

        /// <summary>
        /// Applies a Linux systemd boot unit registration.
        /// </summary>
        /// <param name="name">The systemd unit name.</param>
        /// <param name="description">The systemd unit description.</param>
        /// <param name="command">The service command, or null when removing the unit.</param>
        /// <param name="enabled">Whether to enable the unit.</param>
        /// <param name="nice">The systemd CPU nice value from -20 to 19.</param>
        [ExcludeFromCodeCoverage]
        internal virtual void SetLinuxBootUnit(
            string name, string description, StartupCommand command, bool enabled, int nice)
        {
            LinuxSystemdStartupRegistration.SetEnabled(name, description, command, enabled, nice);
        }

        #endregion
    }
}
