// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.Core.Security.Cryptography;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.Platform.Startup.Models;
using System.Text;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Service.Startup
{
    /// <summary>
    /// Registers the unprivileged tray companion for graphical user sessions.
    /// </summary>
    internal sealed class HardwareMonitorTrayStartupRegistration
    {
        #region Constructor

        /// <summary>
        /// Initializes the tray startup registration with a persistent diagnostics writer.
        /// </summary>
        /// <param name="logWriter">The service startup log.</param>
        /// <param name="sessionCommands">The executor for Linux session commands.</param>
        /// <param name="platform">The operating-system registrations and session handles.</param>
        public HardwareMonitorTrayStartupRegistration(
            ILogger logWriter,
            LinuxTraySessionCommandRunner sessionCommands = null,
            HardwareMonitorTrayStartupPlatform platform = null)
        {
            _logWriter       = logWriter ?? throw new ArgumentNullException(nameof(logWriter));
            _platform        = platform ?? new HardwareMonitorTrayStartupPlatform();
            _sessionCommands = sessionCommands ?? new LinuxTraySessionCommandRunner();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Names the tray companion.
        /// </summary>
        private const string TrayName = "BlackSharp Service";

        /// <summary>
        /// Names the Windows per-login task belonging to this service.
        /// </summary>
        private const string WindowsTaskNamePrefix = "BlackSharp Service Tray ";

        /// <summary>
        /// Locates the system-wide graphical-session autostart entry on Linux.
        /// </summary>
        private const string LinuxDesktopEntryDirectory = "/etc/xdg/autostart";

        /// <summary>
        /// Identifies the active Windows desktop session state returned by Terminal Services.
        /// </summary>
        private const int WindowsActiveSessionState = 0;

        /// <summary>
        /// Names the log source for tray launch failures.
        /// </summary>
        private const string LogSource = "Tray startup";

        /// <summary>
        /// Records tray launch failures through the service logger.
        /// </summary>
        private readonly ILogger _logWriter;

        /// <summary>
        /// Manages the login registrations available on the current platform.
        /// </summary>
        private readonly HardwareMonitorTrayStartupPlatform _platform;

        /// <summary>
        /// Executes login manager queries and desktop launch commands.
        /// </summary>
        private readonly LinuxTraySessionCommandRunner _sessionCommands;

        /// <summary>
        /// Stores the per-service Windows task name.
        /// </summary>
        private string _windowsTaskName;

        /// <summary>
        /// Stores the per-service Linux autostart file path.
        /// </summary>
        private string _linuxDesktopEntryPath;

        #endregion

        #region Public

        /// <summary>
        /// Registers a login launch and starts the tray in user sessions that are already open.
        /// </summary>
        /// <param name="configurationPath">The service configuration file path.</param>
        /// <param name="port">The services TCP port.</param>
        /// <param name="useTLS">Whether the local endpoint requires TLS.</param>
        public void Start(string configurationPath, int port, bool useTLS)
        {
            if (!TryCreateCommand(_platform.ProgramDirectory, configurationPath, port, useTLS, out var command))
            {
                _logWriter.Log(LogLevel.Error, LogSource, "The tray companion executable is not available beside the service.");

                return;
            }

            var serviceID = Convert.ToHexString(SHA3_512.HashData(
                Encoding.UTF8.GetBytes(Path.GetFullPath(configurationPath))))[..32];

            _windowsTaskName = WindowsTaskNamePrefix + serviceID;

            _linuxDesktopEntryPath = Path.Combine(
                LinuxDesktopEntryDirectory,
                "mosaic-service-tray-" + serviceID + ".desktop");

            if (_platform.IsWindows)
            {
                _platform.RegisterWindowsTask(_windowsTaskName, TrayName, command, true);
                StartInActiveWindowsSessions(_windowsTaskName);

                return;
            }

            if (_platform.IsLinux)
            {
                _platform.RegisterLinuxEntry(_linuxDesktopEntryPath, TrayName, command, true);
                StartInActiveLinuxSessions(command);
            }
        }

        /// <summary>
        /// Removes this services login launch after a normal service shutdown.
        /// </summary>
        public void Stop()
        {
            if (_platform.IsWindows && _windowsTaskName != null)
            {
                _platform.RegisterWindowsTask(_windowsTaskName, TrayName, null, false);
            }
            else if (_platform.IsLinux && _linuxDesktopEntryPath != null)
            {
                _platform.RegisterLinuxEntry(_linuxDesktopEntryPath, TrayName, null, false);
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Builds the command and arguments used to launch the tray companion.
        /// </summary>
        /// <param name="baseDirectory">The directory containing the tray executable or assembly.</param>
        /// <param name="configurationPath">The service configuration file path.</param>
        /// <param name="port">The service's TCP port.</param>
        /// <param name="useTLS">Whether the local endpoint requires TLS.</param>
        /// <param name="command">The resulting command.</param>
        /// <returns>Whether the tray executable is present.</returns>
        internal static bool TryCreateCommand(string baseDirectory, string configurationPath, int port, bool useTLS, out StartupCommand command)
        {
            var baseName   = HardwareMonitorUpdateDefaults.TrayExecutableBaseName;
            var executable = Path.Combine(baseDirectory, PlatformOperatingSystem.IsWindows()
                ? baseName + ".exe"
                : baseName);

            var arguments = new List<string>();

            // The tray is a .NET application; if the native executable is missing, try launching the assembly with the .NET runtime.
            if (!File.Exists(executable))
            {
                var assembly = Path.Combine(baseDirectory, baseName + ".dll");

                if (!File.Exists(assembly))
                {
                    command = null;

                    return false;
                }

                executable = "dotnet";
                arguments.Add(assembly);
            }

            arguments.Add("--config");
            arguments.Add(Path.GetFullPath(configurationPath));

            arguments.Add("--port");
            arguments.Add(port.ToString(System.Globalization.CultureInfo.InvariantCulture));

            arguments.Add("--tls");
            arguments.Add(useTLS.ToString());

            command = new StartupCommand(executable, arguments, baseDirectory);

            return true;
        }

        /// <summary>
        /// Requests a transient user service for every already active graphical login.
        /// </summary>
        /// <param name="command">The tray launch command.</param>
        internal void StartInActiveLinuxSessions(StartupCommand command)
        {
            var sessions = _sessionCommands.Run("loginctl", "list-sessions", "--no-legend", "--no-pager");

            if (sessions.ExitCode != 0)
            {
                _logWriter.Log(LogLevel.Error, LogSource, $"Active graphical Linux sessions could not be enumerated: {sessions.Error}");

                return;
            }

            // Query each session's login properties and dispatch graphical user sessions.
            foreach (var line in sessions.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var columns = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                if (columns.Length == 0)
                {
                    continue;
                }

                var sessionID = columns[0];
                var details   = _sessionCommands.Run("loginctl", "show-session", sessionID,
                    "--property=Type", "--property=Class", "--property=User", "--property=Name");

                if (details.ExitCode != 0)
                {
                    continue;
                }

                var properties = details.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Select(value => value.Split('=', 2))
                    .Where(value => value.Length == 2)
                    .ToDictionary(value => value[0], value => value[1], StringComparer.Ordinal);

                if (!properties.TryGetValue("Class", out var sessionClass)
                 || !string.Equals(sessionClass, "user", StringComparison.Ordinal)
                 || !properties.TryGetValue("Type", out var sessionType)
                 || (sessionType != "x11" && sessionType != "wayland")
                 || !properties.TryGetValue("Name", out var userName)
                 || !properties.TryGetValue("User", out var userID)
                 || !int.TryParse(userID, out var parsedUserID))
                {
                    continue;
                }

                var runtimeDirectory = "/run/user/" + parsedUserID;
                var unitName         = "mosaic-tray-" + new string(sessionID.Where(char.IsLetterOrDigit).ToArray());

                var arguments = new List<string>
                {
                    "-u", userName, "--", "env",
                    "XDG_RUNTIME_DIR=" + runtimeDirectory,
                    "DBUS_SESSION_BUS_ADDRESS=unix:path=" + runtimeDirectory + "/bus",
                    "systemd-run", "--user", "--collect", "--unit=" + unitName,
                    command.ExecutablePath,
                };

                arguments.AddRange(command.Arguments);

                var result = _sessionCommands.Run("runuser", arguments.ToArray());

                if (result.ExitCode != 0)
                {
                    _logWriter.Log(LogLevel.Error, LogSource, $"The tray companion could not start in Linux session {sessionID}: {result.Error}");
                }
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Starts the task in sessions that were already logged in when the service became available.
        /// </summary>
        /// <param name="taskName">The task name unique to this service.</param>
        private void StartInActiveWindowsSessions(string taskName)
        {
            var sessions   = _platform.GetWindowsSessions();
            using var task = _platform.OpenWindowsTask(taskName);

            // Launch the tray in each active Windows session with a positive desktop session identifier.
            foreach (var session in sessions)
            {
                if (session.State != WindowsActiveSessionState || session.ID <= 0)
                {
                    continue;
                }
                try
                {
                    task.Run(session.ID);
                }
                catch (Exception ex)
                {
                    _logWriter.Log(LogLevel.Error, LogSource, $"The tray companion could not start in Windows session {session.ID}.", ex);
                }
            }
        }

        #endregion
    }
}
