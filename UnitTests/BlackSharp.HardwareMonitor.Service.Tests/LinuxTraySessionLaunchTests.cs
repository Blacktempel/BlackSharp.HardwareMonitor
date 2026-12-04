// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.Service.Hosting;
using BlackSharp.HardwareMonitor.Service.Startup;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.Platform.Startup.Models;
using System.Runtime.InteropServices;

namespace BlackSharp.HardwareMonitor.Service.Tests
{
    /// <summary>
    /// Verifies Linux tray launch decisions from simulated login manager output.
    /// </summary>
    [TestClass]
    public sealed class LinuxTraySessionLaunchTests
    {
        #region Public

        /// <summary>
        /// Verifies that only graphical user sessions receive the tray command with their own desktop environment.
        /// </summary>
        [TestMethod]
        public void GraphicalUserSessionsReceiveTheirOwnRuntimePathsAndArguments()
        {
            // Arrange
            var commands = new ScriptedCommands();
            var logger   = new RecordingLogger();
            var launcher = new HardwareMonitorTrayStartupRegistration(logger, commands);
            var command  = new StartupCommand("/opt/Mosaic Desktop/tray",
                new[] { "--config", "/home/synthetic/Service Settings.json", "--port", "23451" },
                "/opt/Mosaic Desktop");

            commands.Enqueue(0, "   \n10 user\n11 user\n12 user\nseat-13 user\n14 user\n15 user\n");
            commands.Enqueue(0, "Class=user\nType=tty\nUser=1500\nName=console\n");
            commands.Enqueue(0, "Class=greeter\nType=x11\nUser=1501\nName=greeter\n");
            commands.Enqueue(1, error: "Session vanished");
            commands.Enqueue(0, "Class=user\nType=wayland\nUser=1503\nName=desktop-a\n");
            commands.Enqueue(1, error: "User manager unavailable");
            commands.Enqueue(0, "Class=user\nType=wayland\nUser=not-a-number\nName=broken\n");
            commands.Enqueue(0, "Class=user\nType=x11\nUser=1505\nName=desktop-b\n");
            commands.Enqueue(0);

            // Act
            launcher.StartInActiveLinuxSessions(command);

            // Assert
            var launches = commands.Invocations.Where(command => command.Executable == "runuser").ToArray();

            Assert.HasCount(2, launches);
            CollectionAssert.AreEqual(new[]
            {
                "-u", "desktop-a", "--", "env",
                "XDG_RUNTIME_DIR=/run/user/1503", "DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1503/bus",
                "systemd-run", "--user", "--collect", "--unit=mosaic-tray-seat13",
                "/opt/Mosaic Desktop/tray", "--config", "/home/synthetic/Service Settings.json", "--port", "23451",
            }, launches[0].Arguments);
            Assert.AreEqual("desktop-b", launches[1].Arguments[1]);
            Assert.AreEqual("XDG_RUNTIME_DIR=/run/user/1505", launches[1].Arguments[4]);
            Assert.AreEqual("The tray companion could not start in Linux session seat-13: User manager unavailable", logger.Messages.Single());
            Assert.AreEqual(0, commands.RemainingReplies);
        }

        /// <summary>
        /// Verifies that an enumeration failure is logged. No tray launch is requested.
        /// </summary>
        [TestMethod]
        public void SessionEnumerationFailureStopsLaunchDiscovery()
        {
            // Arrange
            var commands = new ScriptedCommands();
            var logger   = new RecordingLogger();
            var launcher = new HardwareMonitorTrayStartupRegistration(logger, commands);
            var command  = new StartupCommand("/opt/mosaic/tray", Array.Empty<string>(), "/opt/mosaic");

            commands.Enqueue(1, error: "Not connected to login manager");

            // Act
            launcher.StartInActiveLinuxSessions(command);

            // Assert
            var invocation = commands.Invocations.Single();

            Assert.AreEqual("loginctl", invocation.Executable);
            CollectionAssert.AreEqual(new[] { "list-sessions", "--no-legend", "--no-pager" }, invocation.Arguments);
            Assert.AreEqual("Active graphical Linux sessions could not be enumerated: Not connected to login manager", logger.Messages.Single());
        }

        /// <summary>
        /// Verifies output capture from an owned process that only lists the installed .NET runtimes.
        /// </summary>
        [TestMethod]
        public void SessionCommandRunnerCapturesStandardOutputFromTheDotnetHost()
        {
            // Arrange
            var runner      = new LinuxTraySessionCommandRunner();
            var runtimePath = RuntimeEnvironment.GetRuntimeDirectory();
            var executable  = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
            var host        = Path.GetFullPath(Path.Combine(runtimePath, "..", "..", "..", executable));

            // Act
            var result = runner.Run(host, "--list-runtimes");

            // Assert
            Assert.AreEqual(0, result.ExitCode);
            Assert.Contains("Microsoft.NETCore.App", result.Output);
            Assert.AreEqual(string.Empty, result.Error);
        }

        /// <summary>
        /// Verifies that tray startup and cleanup address the same service-specific registration.
        /// </summary>
        /// <param name="windows">Whether to simulate the Windows startup platform.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void StartAndStopUseOneRegistrationForTheConfiguredService(bool windows)
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("mosaic-tray-registration-");

            try
            {
                var config = Path.Combine(directory.FullName, "service settings.json");
                var tray   = Path.Combine(directory.FullName, HardwareMonitorUpdateDefaults.TrayExecutableBaseName + ".dll");

                File.WriteAllText(tray, "fixture");

                var commands = new ScriptedCommands();
                var logger   = new RecordingLogger();
                var platform = new RecordedPlatform(directory.FullName, windows);
                var launcher = new HardwareMonitorTrayStartupRegistration(logger, commands, platform);
                var runtime  = new HardwareMonitorServiceRuntime("fixture", logger, launcher);
                var options  = new HardwareMonitorServiceOptions { ConfigurationPath = config, Port = 23451, UseTLS = true };

                commands.Enqueue(0);

                // Act
                runtime.StopTray();
                runtime.StartTray(options);
                runtime.StopTray();

                // Assert
                var entries = platform.Entries;

                Assert.HasCount(2, entries);
                Assert.AreEqual(entries[0].Name, entries[1].Name);
                Assert.AreEqual(windows, entries[0].Windows);
                Assert.IsTrue(entries[0].Enabled);
                Assert.IsFalse(entries[1].Enabled);
                Assert.IsNull(entries[1].Command);
                CollectionAssert.AreEqual(new[] { tray, "--config", config, "--port", "23451", "--tls", "True" },
                    entries[0].Command.Arguments.ToArray());

                if (windows)
                {
                    CollectionAssert.AreEqual(new[] { 4, 8 }, platform.Task.Sessions);
                    Assert.IsTrue(platform.Task.IsDisposed);
                    Assert.Contains("Windows session 4", logger.Messages.Single());
                    Assert.IsEmpty(commands.Invocations);
                }
                else
                {
                    Assert.IsEmpty(platform.Task.Sessions);
                    Assert.AreEqual("loginctl", commands.Invocations.Single().Executable);
                    Assert.IsEmpty(logger.Messages);
                }
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that missing tray files do not leave a login task to remove.
        /// </summary>
        [TestMethod]
        public void MissingTrayLauncherIsLoggedWithoutRegisteringACommand()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("mosaic-missing-tray-");

            try
            {
                var commands = new ScriptedCommands();
                var logger   = new RecordingLogger();
                var platform = new RecordedPlatform(directory.FullName, true);
                var launcher = new HardwareMonitorTrayStartupRegistration(logger, commands, platform);

                // Act
                launcher.Start(Path.Combine(directory.FullName, "service.json"), 23451, false);
                launcher.Stop();

                // Assert
                Assert.IsEmpty(platform.Entries);
                Assert.IsEmpty(commands.Invocations);
                Assert.Contains("tray companion executable is not available", logger.Messages.Single());
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Supplies process responses in order and captures the requested arguments.
        /// </summary>
        private sealed class ScriptedCommands : LinuxTraySessionCommandRunner
        {
            #region Fields

            /// <summary>
            /// Stores the process responses in invocation order.
            /// </summary>
            private readonly Queue<ProcessResult> _replies = new();

            #endregion

            #region Properties

            /// <summary>
            /// Gets the requested process commands.
            /// </summary>
            internal List<Invocation> Invocations { get; } = new();

            /// <summary>
            /// Gets the number of responses not requested by the launcher.
            /// </summary>
            internal int RemainingReplies => _replies.Count;

            #endregion

            #region Internal

            /// <inheritdoc/>
            internal override ProcessResult Run(string executable, params string[] arguments)
            {
                Invocations.Add(new Invocation(executable, arguments));

                return _replies.Dequeue();
            }

            /// <summary>
            /// Queues the result for a process invocation.
            /// </summary>
            /// <param name="code">The utility's exit code.</param>
            /// <param name="output">The captured standard output.</param>
            /// <param name="error">The captured standard error.</param>
            internal void Enqueue(int code, string output = "", string error = "")
            {
                _replies.Enqueue(new ProcessResult(code, output, error));
            }

            #endregion
        }

        /// <summary>
        /// Stores one requested launch command.
        /// </summary>
        private sealed class Invocation
        {
            #region Constructor

            /// <summary>
            /// Captures the executable name and its separate arguments.
            /// </summary>
            /// <param name="executable">The process executable.</param>
            /// <param name="arguments">The command-line arguments.</param>
            internal Invocation(string executable, string[] arguments)
            {
                Executable = executable;
                Arguments  = arguments;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the executable requested by the launcher.
            /// </summary>
            internal string Executable { get; }

            /// <summary>
            /// Gets the individual launch arguments.
            /// </summary>
            internal string[] Arguments { get; }

            #endregion
        }

        /// <summary>
        /// Captures the diagnostics emitted by the session launcher.
        /// </summary>
        private sealed class RecordingLogger : ILogger
        {
            #region Properties

            /// <summary>
            /// Gets the logged messages in their original order.
            /// </summary>
            internal List<string> Messages { get; } = new();

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Log(LogLevel level, string source, string message, Exception exception = null)
            {
                Messages.Add(message);
            }

            #endregion
        }

        /// <summary>
        /// Records tray registration requests and supplies a fixed set of desktop sessions.
        /// </summary>
        private sealed class RecordedPlatform : HardwareMonitorTrayStartupPlatform
        {
            #region Constructor

            /// <summary>
            /// Selects the fixture directory and platform.
            /// </summary>
            /// <param name="directory">The directory containing the synthetic tray launcher.</param>
            /// <param name="windows">Whether to simulate Windows.</param>
            internal RecordedPlatform(string directory, bool windows)
            {
                ProgramDirectory = directory;
                IsWindows        = windows;
            }

            #endregion

            #region Properties

            /// <inheritdoc/>
            internal override string ProgramDirectory { get; }

            /// <inheritdoc/>
            internal override bool IsWindows { get; }

            /// <inheritdoc/>
            internal override bool IsLinux => !IsWindows;

            /// <summary>
            /// Gets the fake Windows task opened for session launch.
            /// </summary>
            internal RecordedTask Task { get; } = new();

            /// <summary>
            /// Gets the registration requests in order.
            /// </summary>
            internal List<Registration> Entries { get; } = new();

            #endregion

            #region Internal

            /// <inheritdoc/>
            internal override void RegisterWindowsTask(string name, string displayName, StartupCommand command, bool enabled)
            {
                Entries.Add(new Registration(name, true, enabled, command));
            }

            /// <inheritdoc/>
            internal override void RegisterLinuxEntry(string path, string displayName, StartupCommand command, bool enabled)
            {
                Entries.Add(new Registration(path, false, enabled, command));
            }

            /// <inheritdoc/>
            internal override IReadOnlyList<WindowsSession> GetWindowsSessions()
            {
                return [new(0, 0), new(2, 1), new(4, 0), new(8, 0)];
            }

            /// <inheritdoc/>
            internal override IWindowsTask OpenWindowsTask(string name)
            {
                return Task;
            }

            #endregion
        }

        /// <summary>
        /// Captures an operating-system registration request.
        /// </summary>
        /// <param name="Name">The task name or desktop entry path.</param>
        /// <param name="Windows">Whether the request uses the Windows scheduler.</param>
        /// <param name="Enabled">Whether the registration is enabled.</param>
        /// <param name="Command">The launch command, or null for removal.</param>
        private sealed record Registration(string Name, bool Windows, bool Enabled, StartupCommand Command);

        /// <summary>
        /// Records tray launch requests and simulates a failure for session 4.
        /// </summary>
        private sealed class RecordedTask : HardwareMonitorTrayStartupPlatform.IWindowsTask
        {
            #region Properties

            /// <summary>
            /// Gets the session identifiers passed to the task.
            /// </summary>
            internal List<int> Sessions { get; } = new();

            /// <summary>
            /// Gets whether the launch task was disposed.
            /// </summary>
            internal bool IsDisposed { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Run(int sessionID)
            {
                Sessions.Add(sessionID);

                if (sessionID == 4)
                {
                    throw new InvalidOperationException("Simulated session startup failure.");
                }
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                IsDisposed = true;
            }

            #endregion
        }

        #endregion
    }
}
