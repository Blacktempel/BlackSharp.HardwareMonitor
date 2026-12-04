// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.Platform.Startup.Models;
using BlackSharp.Platform.Startup.Platform.Linux;
using BlackSharp.Platform.Startup.Platform.Windows;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Manages tray login registration and launch for the current desktop user.
    /// </summary>
    internal sealed class HardwareMonitorTrayStartupService : IHardwareMonitorTrayStartupService
    {
        #region Constructor

        /// <summary>
        /// Creates the desktop tray startup service.
        /// </summary>
        public HardwareMonitorTrayStartupService()
            : this(new TrayStartupRuntime())
        {
        }

        /// <summary>
        /// Creates the tray startup service with the specified desktop operations.
        /// </summary>
        /// <param name="runtime">The operating system and desktop operations.</param>
        internal HardwareMonitorTrayStartupService(ITrayStartupRuntime runtime)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Prefixes the current user's Windows login task with a stable product name.
        /// </summary>
        private const string WindowsTaskNamePrefix = "BlackSharp Service Tray ";

        /// <summary>
        /// Names the current user's Linux desktop autostart entry.
        /// </summary>
        private const string LinuxDesktopEntryFileName = "blacksharp-service-tray.desktop";

        /// <summary>
        /// Supplies the desktop registration and tray process operations.
        /// </summary>
        private readonly ITrayStartupRuntime _runtime;

        #endregion

        #region Public

        /// <inheritdoc/>
        public void Apply(bool enabled, bool startAtLogin)
        {
            var platform  = _runtime.Platform;
            var isWindows = platform == OSPlatform.Windows;
            var register  = enabled && startAtLogin;
            StartupCommand command = null;

            if (isWindows)
            {
                var userSID = _runtime.GetCurrentWindowsUserSID();

                if (string.IsNullOrEmpty(userSID))
                {
                    throw new InvalidOperationException("The current Windows user has no security identifier.");
                }

                command = register ? ResolveCommand(isWindows) : null;
                _runtime.SetWindowsLoginTask(
                    WindowsTaskNamePrefix + userSID,
                    LanguageResources.StartTrayAtLoginToolTip,
                    command,
                    register);
            }
            else if (platform == OSPlatform.Linux)
            {
                var desktopEntryPath = Path.Combine(_runtime.GetLinuxAutostartDirectory(), LinuxDesktopEntryFileName);
                command = register ? ResolveCommand(isWindows) : null;
                _runtime.SetLinuxDesktopEntry(
                    desktopEntryPath,
                    "BlackSharp Service",
                    command,
                    register);
            }

            // The service can launch the same tray independently; avoid a redundant process when it already did.
            if (!enabled || _runtime.IsTrayRunning())
            {
                return;
            }

            command ??= ResolveCommand(isWindows);

            if (!_runtime.StartTray(CreateProcessStartInfo(command, isWindows)))
            {
                throw new InvalidOperationException("The tray process could not be started.");
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Resolves the installed tray apphost or its managed assembly.
        /// </summary>
        /// <param name="isWindows">Whether the apphost requires an executable extension.</param>
        /// <returns>The command for the installed tray application.</returns>
        /// <exception cref="FileNotFoundException">Neither form of the tray application is installed.</exception>
        private StartupCommand ResolveCommand(bool isWindows)
        {
            var directory  = _runtime.ApplicationDirectory;
            var baseName   = HardwareMonitorUpdateDefaults.TrayExecutableBaseName;
            var executable = Path.Combine(directory, baseName + (isWindows ? ".exe" : string.Empty));

            if (File.Exists(executable))
            {
                return new StartupCommand(executable, Array.Empty<string>(), directory);
            }

            var assembly = Path.Combine(directory, HardwareMonitorUpdateDefaults.TrayAssemblyName);

            if (File.Exists(assembly))
            {
                return new StartupCommand("dotnet", new[] { assembly }, directory);
            }

            throw new FileNotFoundException("The tray executable was not found.", executable);
        }

        /// <summary>
        /// Creates the immediate launch description for the tray command.
        /// </summary>
        /// <param name="command">The resolved tray command.</param>
        /// <param name="useShell">Whether Windows launches the process through the shell.</param>
        /// <returns>The configured process launch description.</returns>
        private static ProcessStartInfo CreateProcessStartInfo(StartupCommand command, bool useShell)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName         = command.ExecutablePath,
                UseShellExecute  = useShell,
                WindowStyle      = ProcessWindowStyle.Hidden,
                WorkingDirectory = command.WorkingDirectory,
            };

            if (command.Arguments.Count != 0)
            {
                var assembly = command.Arguments[0];

                if (useShell)
                {
                    startInfo.Arguments = "\"" + assembly.Replace("\"", "\\\"") + "\"";
                }
                else
                {
                    startInfo.ArgumentList.Add(assembly);
                }
            }

            return startInfo;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Supplies the desktop facilities used to register and start the tray.
        /// </summary>
        internal interface ITrayStartupRuntime
        {
            #region Properties

            /// <summary>
            /// Gets the platform used for desktop registration.
            /// </summary>
            OSPlatform Platform { get; }

            /// <summary>
            /// Gets the directory containing the tray application.
            /// </summary>
            string ApplicationDirectory { get; }

            #endregion

            #region Public

            /// <summary>
            /// Gets the Windows security identifier of the signed-in user.
            /// </summary>
            /// <returns>The user's SID, or <see langword="null"/> if unavailable.</returns>
            string GetCurrentWindowsUserSID();

            /// <summary>
            /// Gets the directory containing the Linux user's autostart entries.
            /// </summary>
            /// <returns>The user's autostart directory.</returns>
            string GetLinuxAutostartDirectory();

            /// <summary>
            /// Creates or removes the user's Windows tray login task.
            /// </summary>
            /// <param name="name">The login task name.</param>
            /// <param name="description">The localized task description.</param>
            /// <param name="command">The tray command, or <see langword="null"/> when disabling startup.</param>
            /// <param name="enabled">Whether to enable the login task.</param>
            void SetWindowsLoginTask(string name, string description, StartupCommand command, bool enabled);

            /// <summary>
            /// Creates or removes the user's Linux tray autostart entry.
            /// </summary>
            /// <param name="path">The desktop entry file path.</param>
            /// <param name="name">The desktop entry's display name.</param>
            /// <param name="command">The tray command, or <see langword="null"/> when disabling startup.</param>
            /// <param name="enabled">Whether to enable the desktop entry.</param>
            void SetLinuxDesktopEntry(string path, string name, StartupCommand command, bool enabled);

            /// <summary>
            /// Checks whether the tray instance lease is already held.
            /// </summary>
            /// <returns>Whether a tray instance already holds the lease.</returns>
            bool IsTrayRunning();

            /// <summary>
            /// Starts the tray process described by the launch configuration.
            /// </summary>
            /// <param name="startInfo">The process executable, working directory and arguments.</param>
            /// <returns>Whether the process start returned a handle.</returns>
            bool StartTray(ProcessStartInfo startInfo);

            #endregion
        }

        /// <summary>
        /// Accesses the current user's desktop registration and starts the tray process.
        /// </summary>
        private sealed class TrayStartupRuntime : ITrayStartupRuntime
        {
            #region Properties

            /// <inheritdoc/>
            public OSPlatform Platform => PlatformOperatingSystem.IsWindows()
                ? OSPlatform.Windows
                : PlatformOperatingSystem.IsLinux() ? OSPlatform.Linux : default;

            /// <inheritdoc/>
            public string ApplicationDirectory => AppContext.BaseDirectory;

            #endregion

            #region Public

            /// <inheritdoc/>
            public string GetCurrentWindowsUserSID()
            {
                if (!PlatformOperatingSystem.IsWindows())
                {
                    return null;
                }

                using var identity = WindowsIdentity.GetCurrent();

                return identity.User?.Value;
            }

            /// <inheritdoc/>
            public string GetLinuxAutostartDirectory()
            {
                return LinuxDesktopAutostartRegistration.GetCurrentUserAutostartDirectory();
            }

            /// <inheritdoc/>
            public void SetWindowsLoginTask(string name, string description, StartupCommand command, bool enabled)
            {
                if (PlatformOperatingSystem.IsWindows())
                {
                    WindowsTaskStartupRegistration.SetCurrentUserLoginTaskEnabled(name, description, command, enabled);
                }
            }

            /// <inheritdoc/>
            public void SetLinuxDesktopEntry(string path, string name, StartupCommand command, bool enabled)
            {
                LinuxDesktopAutostartRegistration.SetEnabled(path, name, command, enabled);
            }

            /// <inheritdoc/>
            public bool IsTrayRunning()
            {
                return HardwareMonitorTrayInstanceLease.IsRunning();
            }

            /// <inheritdoc/>
            public bool StartTray(ProcessStartInfo startInfo)
            {
                using var process = Process.Start(startInfo);

                return process != null;
            }

            #endregion
        }

        #endregion
    }
}
