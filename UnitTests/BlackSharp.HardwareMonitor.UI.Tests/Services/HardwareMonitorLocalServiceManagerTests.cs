// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using System.Diagnostics;
using System.Text.Json;
using LocalServicePlatform = BlackSharp.HardwareMonitor.UI.Services.HardwareMonitorLocalServiceManager.LocalServicePlatform;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies the local service manager's settings, startup and graceful shutdown.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorLocalServiceManagerTests
    {
        #region Public

        /// <summary>
        /// Verifies that a new local service configuration inherits the application language by default.
        /// </summary>
        [TestMethod]
        public void NewConfigurationInheritsApplicationLanguage()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();
            var path = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(root.FullName);

            try
            {
                // Act
                using var manager = new HardwareMonitorLocalServiceManager(root.FullName);

                // Assert
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                Assert.AreEqual(string.Empty, document.RootElement.GetProperty(nameof(HardwareMonitorServiceOptions.Language)).GetString());
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that a local connection edit updates the service port. Unrelated preferences stay intact.
        /// </summary>
        /// <param name="allowRemoteConnections">Whether the service preserves a remote bind address.</param>
        /// <param name="expectedBindAddress">The bind address persisted for the service.</param>
        [TestMethod]
        [DataRow(true, "192.0.2.10")]
        [DataRow(false, "::1")]
        public void SavingLocalConnectionPreservesUnrelatedServiceSettings(bool allowRemoteConnections, string expectedBindAddress)
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();
            var path = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(root.FullName);

            try
            {
                using var manager = new HardwareMonitorLocalServiceManager(root.FullName, defaultServiceLanguage: "de-DE");

                // Model a service-side settings change made after the client opened the file.
                var serviceOptions = new HardwareMonitorServiceOptions
                {
                    AllowRemoteConnections = allowRemoteConnections,
                    Host                   = "192.0.2.10",
                    Language               = "fr-FR",
                    Port                   = 43000,
                };
                File.WriteAllText(path, JsonSerializer.Serialize(serviceOptions));

                var connection = new HardwareMonitorConnectionOptions
                {
                    AuthenticationToken = "client-only-token",
                    Host                = " 0:0:0:0:0:0:0:1 ",
                    Port                = 43001,
                    UseLocalTransport   = true,
                    UseTLS              = true,
                };

                // Act
                manager.SaveConnectionOptions(connection);

                // Assert
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                var persisted = document.RootElement;
                Assert.AreEqual(expectedBindAddress, persisted.GetProperty(nameof(HardwareMonitorServiceOptions.Host)).GetString());
                Assert.AreEqual("fr-FR", persisted.GetProperty(nameof(HardwareMonitorServiceOptions.Language)).GetString());
                Assert.AreEqual(connection.Port, persisted.GetProperty(nameof(HardwareMonitorServiceOptions.Port)).GetInt32());
                Assert.IsTrue(persisted.GetProperty(nameof(HardwareMonitorServiceOptions.UseTLS)).GetBoolean());
                Assert.AreEqual("::1", manager.ConnectionOptions.Host);
                Assert.AreEqual(string.Empty, manager.ConnectionOptions.AuthenticationToken);
                Assert.AreEqual("client-only-token", connection.AuthenticationToken);
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that only local IPC using the current service port is considered manageable.
        /// </summary>
        [TestMethod]
        public void RemoteConnectionCannotChangeTheLocalServiceEndpoint()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();
            var path = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(root.FullName);

            try
            {
                using var manager = new HardwareMonitorLocalServiceManager(root.FullName, defaultServiceLanguage: "fr-FR");

                var initial = File.ReadAllText(path);
                var remote  = new HardwareMonitorConnectionOptions
                {
                    Host = "server.example.invalid",
                    Port = 43100,
                };

                // Act
                manager.SaveConnectionOptions(remote);
                var remoteManageable = manager.CanManageConnection(remote);

                remote.UseLocalTransport = true;
                manager.SaveConnectionOptions(remote);
                var otherPortManageable = manager.CanManageConnection(remote);

                var localManageable = manager.CanManageConnection(manager.ConnectionOptions);

                // Assert
                Assert.IsFalse(remoteManageable);
                Assert.IsFalse(otherPortManageable);
                Assert.IsTrue(localManageable);
                Assert.AreEqual(initial, File.ReadAllText(path));

                using var document = JsonDocument.Parse(initial);
                Assert.AreEqual("fr-FR", document.RootElement.GetProperty(nameof(HardwareMonitorServiceOptions.Language)).GetString());
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies reuse of a compatible service and the configured exit policy.
        /// </summary>
        /// <param name="keepRunning">Whether the service stays running when the UI closes.</param>
        /// <param name="startsWithSystem">Whether the service is configured to start with the system.</param>
        [TestMethod]
        [DataRow(true, false)]
        [DataRow(false, true)]
        public async Task ReachableServiceIsReusedAndLeftRunning(bool keepRunning, bool startsWithSystem)
        {
            // Arrange
            using var runtime = new ScriptedRuntime();
            using var probe   = await CreateProtocolStreamAsync(CreateHelloResult());
            runtime.Connections.Enqueue(probe);

            runtime.SaveSettings(new HardwareMonitorServiceOptions
            {
                KeepServiceRunningOnExit = keepRunning,
                StartWithOperatingSystem = startsWithSystem,
                Port                     = 42101,
            });

            using var manager = runtime.CreateManager();

            // Act
            await manager.EnsureStartedAsync(CancellationToken.None);
            var timing = manager.CreateTimingDiagnostics();
            manager.Dispose();

            // Assert
            Assert.IsNull(runtime.StartInfo);
            CollectionAssert.AreEqual(new[] { 42101 }, runtime.ConnectedPorts);
            Assert.AreEqual(1, timing.LastLocalServiceProbeAttemptCount);
            Assert.IsNull(timing.LastLocalServiceProcessStartDurationMilliseconds);
            Assert.AreEqual(0L, timing.LastLocalServiceReachableWaitDurationMilliseconds);
            Assert.IsTrue((await probe.GetRequestsAsync()).Single() is HelloProtocolMessage { RequestID: 1 });
        }

        /// <summary>
        /// Verifies recovery from an incompatible connection and the graceful shutdown protocol.
        /// </summary>
        [TestMethod]
        public async Task IncompatibleProbeStartsTheServiceAndDisposeRequestsShutdown()
        {
            // Arrange
            using var runtime = new ScriptedRuntime { Process = new ScriptedProcess() };
            using var incompatible = await CreateProtocolStreamAsync(CreateHelloResult(HardwareMonitorProtocolDefaults.ProtocolVersion + 1));
            using var startupProbe = await CreateProtocolStreamAsync(CreateHelloResult());
            using var shutdownProbe = await CreateProtocolStreamAsync(CreateHelloResult(), CreateShutdownResult());

            runtime.Connections.Enqueue(incompatible);
            runtime.Connections.Enqueue(null);
            runtime.Connections.Enqueue(startupProbe);
            runtime.Connections.Enqueue(shutdownProbe);
            runtime.CreateLaunchArtifact(true);

            using var manager = runtime.CreateManager();
            var expectedPort = manager.ConnectionOptions.Port;

            // Act
            await manager.EnsureStartedAsync(CancellationToken.None);
            var timing = manager.CreateTimingDiagnostics();
            manager.Dispose();
            manager.Dispose();

            // Assert
            Assert.AreEqual(3, timing.LastLocalServiceProbeAttemptCount);
            Assert.IsNotNull(timing.LastLocalServiceProcessStartDurationMilliseconds);
            Assert.IsNotNull(timing.LastLocalServiceStartupDurationMilliseconds);
            Assert.IsNotNull(runtime.StartInfo);
            Assert.IsTrue(runtime.StartInfo.ArgumentList.Contains(runtime.SettingsPath)
                || runtime.StartInfo.Arguments.Contains(runtime.SettingsPath, StringComparison.Ordinal));
            Assert.AreEqual(string.Empty, runtime.StartInfo.Verb);
            CollectionAssert.AreEqual(new[] { expectedPort, expectedPort, expectedPort, expectedPort }, runtime.ConnectedPorts);
            CollectionAssert.AreEqual(new[] { 5000 }, runtime.Process.WaitTimeouts);
            Assert.AreEqual(1, runtime.Process.DisposeCount);
            Assert.IsTrue((await startupProbe.GetRequestsAsync()).Single() is HelloProtocolMessage { RequestID: 1 });

            var shutdownMessages = await shutdownProbe.GetRequestsAsync();
            Assert.HasCount(2, shutdownMessages);
            Assert.IsTrue(shutdownMessages[0] is HelloProtocolMessage { RequestID: 1 });
            Assert.IsTrue(shutdownMessages[1] is ShutdownServiceProtocolMessage { RequestID: 2 });
        }

        /// <summary>
        /// Checks that startup distinguishes a process exit from an unresponsive service.
        /// A rejected shutdown handshake ends cleanup without waiting for the process.
        /// </summary>
        /// <param name="processExits">Whether the launched process exits before becoming reachable.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task StartupFailureChecksProcessStateAndAttemptsOrderlyCleanup(bool processExits)
        {
            // Arrange
            using var runtime = new ScriptedRuntime
            {
                Process                  = new ScriptedProcess { HasExited = processExits, ExitCode = 17 },
                AdvanceClockOnConnection = processExits ? 0 : 2,
            };
            using var rejectedShutdown = await CreateProtocolStreamAsync(CreateShutdownResult());
            runtime.Connections.Enqueue(null);
            runtime.Connections.Enqueue(null);
            runtime.Connections.Enqueue(rejectedShutdown);
            runtime.CreateLaunchArtifact(true);
            runtime.SaveSettings(new HardwareMonitorServiceOptions { KeepServiceRunningOnExit = true });

            using var manager = runtime.CreateManager();

            // Act and assert
            if (processExits)
            {
                var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                    () => manager.EnsureStartedAsync(CancellationToken.None));
                StringAssert.Contains(error.Message, "exit code 17");
            }
            else
            {
                await Assert.ThrowsExactlyAsync<TimeoutException>(() => manager.EnsureStartedAsync(CancellationToken.None));
            }

            var timing = manager.CreateTimingDiagnostics();
            manager.Dispose();

            // Assert
            Assert.AreEqual(2, timing.LastLocalServiceProbeAttemptCount);
            Assert.IsNotNull(timing.LastLocalServiceReachableWaitDurationMilliseconds);
            Assert.HasCount(3, runtime.ConnectedPorts);
            Assert.IsEmpty(runtime.Process.WaitTimeouts);
            Assert.AreEqual(1, runtime.Process.DisposeCount);
            Assert.IsTrue((await rejectedShutdown.GetRequestsAsync()).Single() is HelloProtocolMessage { RequestID: 1 });
        }

        /// <summary>
        /// Verifies cancellation propagation and an orderly shutdown request on a separate connection.
        /// </summary>
        [TestMethod]
        public async Task CancellationDuringStartupRequestsCleanupWithItsOwnConnectionToken()
        {
            // Arrange
            using var callerCancellation = new CancellationTokenSource();
            using var runtime = new ScriptedRuntime
            {
                Process            = new ScriptedProcess(),
                CancelOnConnection = 2,
                CallerCancellation = callerCancellation,
            };
            using var cleanup = await CreateProtocolStreamAsync(CreateHelloResult(), CreateShutdownResult());
            runtime.Connections.Enqueue(null);
            runtime.Connections.Enqueue(cleanup);
            runtime.CreateLaunchArtifact(true);
            runtime.SaveSettings(new HardwareMonitorServiceOptions { KeepServiceRunningOnExit = true });

            using var manager = runtime.CreateManager();

            // Act
            await Assert.ThrowsExactlyAsync<OperationCanceledException>(
                () => manager.EnsureStartedAsync(callerCancellation.Token));
            manager.Dispose();

            // Assert
            Assert.HasCount(3, runtime.ConnectedPorts);
            Assert.AreEqual(1, runtime.Process.DisposeCount);
            Assert.IsEmpty(runtime.Process.WaitTimeouts);
            Assert.IsTrue((await cleanup.GetRequestsAsync()).Last() is ShutdownServiceProtocolMessage { RequestID: 2 });
        }

        /// <summary>
        /// Verifies that missing launch artifacts or a failed launch stops connection probing.
        /// </summary>
        /// <param name="executablePresent">Whether the synthetic executable is available.</param>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task FailedLaunchDoesNotRetryTheServiceEndpoint(bool executablePresent)
        {
            // Arrange
            using var runtime = new ScriptedRuntime();
            runtime.Connections.Enqueue(null);
            if (executablePresent)
            {
                runtime.CreateLaunchArtifact(false);
            }

            using var manager = runtime.CreateManager();

            // Act and assert
            if (executablePresent)
            {
                await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => manager.EnsureStartedAsync(CancellationToken.None));
                Assert.IsNotNull(runtime.StartInfo);
            }
            else
            {
                await Assert.ThrowsExactlyAsync<FileNotFoundException>(() => manager.EnsureStartedAsync(CancellationToken.None));
                Assert.IsNull(runtime.StartInfo);
            }

            // Assert
            Assert.HasCount(1, runtime.ConnectedPorts);
        }

        /// <summary>
        /// Verifies Linux apphost and managed-assembly resolution, including the optional PolicyKit command.
        /// </summary>
        /// <param name="requiresPolicyKit">Whether the launch requires PolicyKit.</param>
        /// <param name="managedAssembly">Whether the service has a managed assembly available.</param>
        [TestMethod]
        [DataRow(false, false)]
        [DataRow(false, true)]
        [DataRow(true, true)]
        public async Task LinuxLaunchBuildsTheCorrectArgumentList(bool requiresPolicyKit, bool managedAssembly)
        {
            // Arrange
            using var runtime = new ScriptedRuntime
            {
                Platform           = LocalServicePlatform.Linux,
                PolicyKitAvailable = true,
                Process            = new ScriptedProcess(),
            };
            using var probe = await CreateProtocolStreamAsync(CreateHelloResult());
            runtime.Connections.Enqueue(null);
            runtime.Connections.Enqueue(probe);
            runtime.CreateLaunchArtifact(managedAssembly);
            runtime.SaveSettings(new HardwareMonitorServiceOptions { KeepServiceRunningOnExit = true });

            using var manager = runtime.CreateManager(requiresPolicyKit);

            // Act
            await manager.EnsureStartedAsync(CancellationToken.None);

            // Assert
            var start = runtime.StartInfo;
            Assert.AreEqual(runtime.ExecutableDirectory, start.WorkingDirectory);
            Assert.IsFalse(start.UseShellExecute);
            Assert.IsTrue(start.ArgumentList.Contains("--config"));
            Assert.IsTrue(start.ArgumentList.Contains(runtime.SettingsPath));
            Assert.IsTrue(start.ArgumentList.Contains(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Assert.IsFalse(start.ArgumentList.Contains("--local-client"));

            if (requiresPolicyKit)
            {
                Assert.AreEqual("/bin/sh", start.FileName);
                CollectionAssert.AreEqual(
                    new[] { "-c", "ulimit -S -n 1024 && exec \"$@\"", "blacksharp-pkexec", "/usr/bin/pkexec", "--keep-cwd", "--disable-internal-agent" },
                    start.ArgumentList.Take(6).ToArray());
            }
            else if (!managedAssembly)
            {
                Assert.AreEqual(Path.Combine(runtime.ExecutableDirectory, "Test.Service"), start.FileName);
            }

            if (managedAssembly)
            {
                Assert.IsTrue(start.ArgumentList.Contains(Path.Combine(runtime.ExecutableDirectory, "Test.Service.dll")));
            }
        }

        /// <summary>
        /// Checks that elevated Linux startup fails when PolicyKit is missing.
        /// On Windows, startup requests elevation via the <c>runas</c> verb.
        /// </summary>
        /// <param name="linux">Whether to resolve a Linux or Windows launch.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ElevatedLaunchRespectsTheConfiguredPlatform(bool linux)
        {
            // Arrange
            using var runtime = new ScriptedRuntime
            {
                Platform = linux ? LocalServicePlatform.Linux : LocalServicePlatform.Windows,
                Process  = new ScriptedProcess(),
            };
            using var probe = await CreateProtocolStreamAsync(CreateHelloResult());
            runtime.Connections.Enqueue(null);
            runtime.Connections.Enqueue(probe);
            runtime.CreateLaunchArtifact(false);
            runtime.SaveSettings(new HardwareMonitorServiceOptions { KeepServiceRunningOnExit = true });

            using var manager = runtime.CreateManager(true);

            // Act and assert
            if (linux)
            {
                var error = await Assert.ThrowsExactlyAsync<FileNotFoundException>(
                    () => manager.EnsureStartedAsync(CancellationToken.None));
                Assert.AreEqual("/usr/bin/pkexec", error.FileName);
                Assert.IsNull(runtime.StartInfo);
            }
            else
            {
                await manager.EnsureStartedAsync(CancellationToken.None);

                Assert.AreEqual(Path.Combine(runtime.ExecutableDirectory, "Test.Service.exe"), runtime.StartInfo.FileName);
                Assert.IsTrue(runtime.StartInfo.UseShellExecute);
                Assert.AreEqual("runas", runtime.StartInfo.Verb);
                StringAssert.Contains(runtime.StartInfo.Arguments, "\"--local-client\" \"S-1-5-21-1000\"");
            }
        }

        /// <summary>
        /// Verifies that a corrupt settings file is replaced using the supplied default language.
        /// </summary>
        [TestMethod]
        public void InvalidServiceSettingsAreReplacedWithUsableDefaults()
        {
            // Arrange
            using var runtime = new ScriptedRuntime();
            File.WriteAllText(runtime.SettingsPath, "{bad-settings");

            // Act
            using var manager = runtime.CreateManager();

            // Assert
            Assert.IsTrue(manager.ConnectionOptions.UseLocalTransport);
            Assert.AreEqual(new HardwareMonitorServiceOptions().Port, manager.ConnectionOptions.Port);
            using var document = JsonDocument.Parse(File.ReadAllText(runtime.SettingsPath));
            Assert.AreEqual("en-US", document.RootElement.GetProperty(nameof(HardwareMonitorServiceOptions.Language)).GetString());
            Assert.IsEmpty(runtime.ConnectedPorts);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a response advertising the selected protocol version.
        /// </summary>
        /// <param name="version">The synthetic protocol version.</param>
        /// <returns>The Hello response.</returns>
        private static HelloResultProtocolMessage CreateHelloResult(int version = HardwareMonitorProtocolDefaults.ProtocolVersion)
        {
            return new HelloResultProtocolMessage
            {
                RequestID    = 1,
                Capabilities = new HardwareMonitorProtocolCapabilities { ProtocolVersion = version },
            };
        }

        /// <summary>
        /// Creates the success response to a shutdown command.
        /// </summary>
        /// <returns>The simulated command result.</returns>
        private static CommandResultProtocolMessage CreateShutdownResult()
        {
            return new CommandResultProtocolMessage
            {
                RequestID = 2,
                Result    = HardwareMonitorCommandResult.Successful(),
            };
        }

        /// <summary>
        /// Serializes the supplied replies into an isolated response stream.
        /// </summary>
        /// <param name="responses">The responses returned by the connection.</param>
        /// <returns>The scripted stream containing the replies.</returns>
        private static async Task<ProtocolStream> CreateProtocolStreamAsync(params HardwareMonitorProtocolMessage[] responses)
        {
            using var payload = new MemoryStream();

            // Write each scripted reply as a complete framed protocol message.
            foreach (var response in responses)
            {
                await HardwareMonitorProtocolStream.WriteMessageAsync(payload, response, CancellationToken.None);
            }

            return new ProtocolStream(payload.ToArray());
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Provides isolated service settings and captures the simulated process launches or connection attempts.
        /// </summary>
        private sealed class ScriptedRuntime : HardwareMonitorLocalServiceManager.ILocalServiceRuntime, IDisposable
        {
            #region Fields

            /// <summary>
            /// Contains the simulated executable name.
            /// </summary>
            private const string TestExecutableBaseName = "Test.Service";

            /// <summary>
            /// Holds the temporary executable and settings directory.
            /// </summary>
            private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory();

            /// <summary>
            /// Holds the controllable startup clock.
            /// </summary>
            private readonly StartupClock _clock = new();

            #endregion

            #region Properties

            /// <inheritdoc/>
            public string ExecutableDirectory => _root.FullName;

            /// <inheritdoc/>
            public LocalServicePlatform Platform { get; set; }

            /// <inheritdoc/>
            public bool PolicyKitAvailable { get; set; }

            /// <inheritdoc/>
            public TimeProvider Clock => _clock;

            /// <summary>
            /// Gets the isolated service settings path.
            /// </summary>
            public string SettingsPath => HardwareMonitorConfigurationPaths.GetServiceSettingsPath(_root.FullName);

            /// <summary>
            /// Gets the remaining connection streams; null entries model connection failures.
            /// </summary>
            public Queue<Stream> Connections { get; } = new();

            /// <summary>
            /// Gets the ports used by the connection attempts.
            /// </summary>
            public List<int> ConnectedPorts { get; } = new();

            /// <summary>
            /// Gets or sets the process returned by the scripted launch.
            /// </summary>
            public ScriptedProcess Process { get; set; }

            /// <summary>
            /// Gets the recorded process launch configuration.
            /// </summary>
            public ProcessStartInfo StartInfo { get; private set; }

            /// <summary>
            /// Gets or sets the connection number at which the clock passes the startup deadline.
            /// </summary>
            public int AdvanceClockOnConnection { get; set; }

            /// <summary>
            /// Gets or sets the connection number at which caller cancellation occurs.
            /// </summary>
            public int CancelOnConnection { get; set; }

            /// <summary>
            /// Gets or sets the token source to cancel on the selected connection.
            /// </summary>
            public CancellationTokenSource CallerCancellation { get; set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public string GetLocalClientIdentifier()
            {
                return Platform == LocalServicePlatform.Windows ? "S-1-5-21-1000" : null;
            }

            /// <inheritdoc/>
            public Task<Stream> ConnectAsync(int port, CancellationToken cancellationToken)
            {
                ConnectedPorts.Add(port);
                if (ConnectedPorts.Count == CancelOnConnection)
                {
                    CallerCancellation.Cancel();
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (ConnectedPorts.Count == AdvanceClockOnConnection)
                {
                    _clock.Advance(TimeSpan.FromMinutes(1));
                }

                if (Connections.Count == 0)
                {
                    _clock.Advance(TimeSpan.FromMinutes(1));
                    return Task.FromException<Stream>(new IOException("No scripted endpoint remains."));
                }

                var stream = Connections.Dequeue();

                return stream != null
                    ? Task.FromResult(stream)
                    : Task.FromException<Stream>(new IOException("The scripted endpoint is unavailable."));
            }

            /// <inheritdoc/>
            public HardwareMonitorLocalServiceManager.IManagedServiceProcess Start(ProcessStartInfo startInfo)
            {
                StartInfo = startInfo;

                return Process;
            }

            /// <summary>
            /// Creates the service manager using the recorded runtime operations.
            /// </summary>
            /// <param name="requireElevation">Whether to build an elevated launch configuration.</param>
            /// <returns>The manager configured to use this fixture.</returns>
            public HardwareMonitorLocalServiceManager CreateManager(bool requireElevation = false)
            {
                return new HardwareMonitorLocalServiceManager(_root.FullName, this, TestExecutableBaseName, requireElevation, "en-US");
            }

            /// <summary>
            /// Writes inert launch artifacts for the chosen executable form.
            /// </summary>
            /// <param name="managedAssembly">Whether to create a managed assembly file name.</param>
            public void CreateLaunchArtifact(bool managedAssembly)
            {
                if (managedAssembly)
                {
                    File.WriteAllText(Path.Combine(_root.FullName, TestExecutableBaseName + ".dll"), "Not an executable.");
                    return;
                }

                File.WriteAllText(Path.Combine(_root.FullName, TestExecutableBaseName + ".exe"), "Not an executable.");
                File.WriteAllText(Path.Combine(_root.FullName, TestExecutableBaseName), "Not an executable.");
            }

            /// <summary>
            /// Serializes the supplied options to the isolated settings path.
            /// </summary>
            /// <param name="options">The service settings to persist.</param>
            public void SaveSettings(HardwareMonitorServiceOptions options)
            {
                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(options));
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                // Close any unconsumed test connections still held by the scripted runtime.
                foreach (var connection in Connections)
                {
                    connection?.Dispose();
                }

                _root.Delete(true);
            }

            #endregion
        }

        /// <summary>
        /// Provides an explicit monotonic timestamp for startup deadline tests.
        /// </summary>
        private sealed class StartupClock : TimeProvider
        {
            #region Fields

            /// <summary>
            /// Contains the current synthetic timestamp in TimeSpan ticks.
            /// </summary>
            private long _timestamp;

            #endregion

            #region Properties

            /// <inheritdoc/>
            public override long TimestampFrequency => TimeSpan.TicksPerSecond;

            #endregion

            #region Public

            /// <inheritdoc/>
            public override long GetTimestamp()
            {
                return _timestamp;
            }

            /// <summary>
            /// Moves the startup clock forward by the supplied duration.
            /// </summary>
            /// <param name="elapsed">The elapsed duration.</param>
            public void Advance(TimeSpan elapsed)
            {
                _timestamp += elapsed.Ticks;
            }

            #endregion
        }

        /// <summary>
        /// Records process waits and handle releases.
        /// </summary>
        private sealed class ScriptedProcess : HardwareMonitorLocalServiceManager.IManagedServiceProcess
        {
            #region Properties

            /// <inheritdoc/>
            public bool HasExited { get; set; }

            /// <inheritdoc/>
            public int ExitCode { get; set; }

            /// <summary>
            /// Gets the exit wait timeouts received by the process handle.
            /// </summary>
            public List<int> WaitTimeouts { get; } = new();

            /// <summary>
            /// Gets the number of handle release requests.
            /// </summary>
            public int DisposeCount { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void WaitForExit(int timeoutMilliseconds)
            {
                WaitTimeouts.Add(timeoutMilliseconds);
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                ++DisposeCount;
            }

            #endregion
        }

        /// <summary>
        /// Returns protocol replies from memory and retains requests in a separate buffer.
        /// </summary>
        private sealed class ProtocolStream : MemoryStream
        {
            #region Constructor

            /// <summary>
            /// Exposes the framed responses as the readable stream.
            /// </summary>
            /// <param name="responses">The complete framed response data.</param>
            public ProtocolStream(byte[] responses)
                : base(responses, false)
            {
            }

            #endregion

            #region Fields

            /// <summary>
            /// Contains all bytes written by the service manager.
            /// </summary>
            private readonly MemoryStream _requests = new();

            #endregion

            #region Properties

            /// <inheritdoc/>
            public override bool CanWrite => true;

            #endregion

            #region Public

            /// <inheritdoc/>
            public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                return _requests.WriteAsync(buffer, offset, count, cancellationToken);
            }

            /// <inheritdoc/>
            public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
            {
                return _requests.WriteAsync(buffer, cancellationToken);
            }

            /// <summary>
            /// Decodes the protocol messages written to the stream.
            /// </summary>
            /// <returns>The requests in write order.</returns>
            public async Task<IReadOnlyList<HardwareMonitorProtocolMessage>> GetRequestsAsync()
            {
                using var input = new MemoryStream(_requests.ToArray(), false);
                var messages = new List<HardwareMonitorProtocolMessage>();

                // Read successive messages from the recorded request bytes.
                while (input.Position < input.Length)
                {
                    messages.Add(await HardwareMonitorProtocolStream.ReadMessageAsync(input, CancellationToken.None));
                }

                return messages;
            }

            #endregion

            #region Protected

            /// <inheritdoc/>
            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _requests.Dispose();
                }

                base.Dispose(disposing);
            }

            #endregion
        }

        #endregion
    }
}
