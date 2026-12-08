// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Service.Configuration;
using BlackSharp.HardwareMonitor.Service.Hosting;
using BlackSharp.HardwareMonitor.Tests;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Service.Hosting;
using System.Threading.Channels;

namespace BlackSharp.HardwareMonitor.Service.Tests
{
    /// <summary>
    /// Verifies the service lifecycle with isolated configuration files and simulated server sessions.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorServiceHostTests
    {
        #region Public

        /// <summary>
        /// Verifies that a restart reloads the endpoint and startup settings from disk.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public async Task RestartReloadsTheEndpointAndLeavesTheTrayRegisteredUntilShutdown()
        {
            // Arrange
            using var culture = new TestCultureScope();

            var runtime = new ScriptedRuntime();
            var logger  = new RecordingLogger();
            var host    = new HardwareMonitorServiceHost(runtime, logger);

            using var directory = new TemporaryDirectory();
            using var timeout   = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            var options = new HardwareMonitorServiceOptions { ConfigurationPath = directory.ConfigurationPath, Port = 23451 };

            // Act
            var running = host.RunAsync(options, null, timeout.Token);
            var first   = await runtime.NextSessionAsync(timeout.Token);

            HardwareMonitorServiceOptionsFilePersistence.Save(directory.ConfigurationPath, new HardwareMonitorServiceOptions
            {
                Port                     = 23452,
                UseTLS                   = true,
                StartWithOperatingSystem = true,
                ServiceStartupPriority   = HardwareMonitorServiceStartupPriority.High,
            });

            first.RestartRequested.SetResult(true);

            var second = await runtime.NextSessionAsync(timeout.Token);

            Assert.AreEqual(0, runtime.TrayStops);
            second.RestartRequested.SetResult(false);

            await running.WaitAsync(timeout.Token);

            // Assert
            Assert.AreEqual(23451, first.Options.Port);
            Assert.AreEqual(23452, second.Options.Port);

            Assert.IsTrue(second.Options.UseTLS);
            Assert.AreEqual(directory.ConfigurationPath, second.Options.ConfigurationPath);

            CollectionAssert.AreEqual(new[] { false, true }, runtime.BootPreferences);
            CollectionAssert.AreEqual(
                new[] { HardwareMonitorServiceStartupPriority.Normal, HardwareMonitorServiceStartupPriority.High },
                runtime.BootPriorities);

            CollectionAssert.AreEqual(new[] { 23451, 23452 }, runtime.TrayPorts);

            Assert.AreEqual(1, runtime.TrayStops);
            Assert.IsEmpty(logger.Sources);
        }

        /// <summary>
        /// Verifies that an owner exit respects the retention and boot preferences.
        /// </summary>
        /// <param name="keepRunning">Whether the configuration retains the service after its owner exits.</param>
        /// <param name="bootEnabled">Whether the configuration starts the service at boot.</param>
        /// <param name="expectCancellation">Whether the service session must be canceled.</param>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        [DataRow(false, false, true)]
        [DataRow(true, false, false)]
        [DataRow(false, true, false)]
        public async Task OwnerExitStopsOnlyAnOwnedNonPersistentService(
            bool keepRunning, bool bootEnabled, bool expectCancellation)
        {
            // Arrange
            using var culture = new TestCultureScope();

            var runtime = new ScriptedRuntime();
            var host    = new HardwareMonitorServiceHost(runtime, new RecordingLogger());

            using var directory = new TemporaryDirectory();
            using var timeout   = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            var options = new HardwareMonitorServiceOptions
            {
                ConfigurationPath        = directory.ConfigurationPath,
                KeepServiceRunningOnExit = keepRunning,
                StartWithOperatingSystem = bootEnabled,
            };

            // Act
            var running = host.RunAsync(options, Task.CompletedTask, timeout.Token);
            var session = await runtime.NextSessionAsync(timeout.Token);

            session.RestartRequested.SetResult(false);
            await running.WaitAsync(timeout.Token);

            // Assert
            Assert.AreEqual(expectCancellation, session.CancellationToken.IsCancellationRequested);
            Assert.AreEqual(1, runtime.TrayStops);
        }

        /// <summary>
        /// Verifies that an owner exit uses the retention setting reloaded by the active server session.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public async Task OwnerExitUsesTheReloadedRetentionSetting()
        {
            // Arrange
            using var culture = new TestCultureScope();

            var runtime   = new ScriptedRuntime();
            var host      = new HardwareMonitorServiceHost(runtime, new RecordingLogger());
            var ownerExit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            using var directory = new TemporaryDirectory();
            using var timeout   = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            var options = new HardwareMonitorServiceOptions
            {
                ConfigurationPath        = directory.ConfigurationPath,
                KeepServiceRunningOnExit = true,
            };

            var running = host.RunAsync(options, ownerExit.Task, timeout.Token);
            var first   = await runtime.NextSessionAsync(timeout.Token);

            HardwareMonitorServiceOptionsFilePersistence.Save(directory.ConfigurationPath, new HardwareMonitorServiceOptions
            {
                KeepServiceRunningOnExit = false,
            });

            // Act
            first.RestartRequested.SetResult(true);
            var second = await runtime.NextSessionAsync(timeout.Token);
            ownerExit.SetResult();
            await running.WaitAsync(timeout.Token);

            // Assert
            Assert.IsTrue(first.Options.KeepServiceRunningOnExit);
            Assert.IsFalse(second.Options.KeepServiceRunningOnExit);
            Assert.IsTrue(second.CancellationToken.IsCancellationRequested);
            Assert.AreEqual(1, runtime.TrayStops);
        }

        /// <summary>
        /// Verifies that rejected startup registration is cleared. Tray failures are logged and the server still runs.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public async Task RejectedBootPreferenceIsPersistedAndTrayErrorsDoNotStopTheSession()
        {
            // Arrange
            using var culture = new TestCultureScope();

            var runtime = new ScriptedRuntime { RejectBoot = true, RejectTray = true };
            var logger  = new RecordingLogger();
            var host    = new HardwareMonitorServiceHost(runtime, logger);

            using var directory = new TemporaryDirectory();
            using var timeout   = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            var options = new HardwareMonitorServiceOptions
            {
                ConfigurationPath        = directory.ConfigurationPath,
                StartWithOperatingSystem = true,
            };

            // Act
            var running = host.RunAsync(options, null, timeout.Token);
            var session = await runtime.NextSessionAsync(timeout.Token);

            session.RestartRequested.SetResult(false);
            await running.WaitAsync(timeout.Token);

            var savedOptions = HardwareMonitorServiceOptionsFilePersistence.Load(directory.ConfigurationPath);

            // Assert
            Assert.IsFalse(session.Options.StartWithOperatingSystem);
            Assert.IsFalse(savedOptions.StartWithOperatingSystem);
            CollectionAssert.AreEqual(new[] { true, false }, runtime.BootPreferences);
            CollectionAssert.AreEqual(new[] { "Operating-system startup", "Tray startup", "Tray cleanup" }, logger.Sources);
        }

        /// <summary>
        /// Verifies that shutdown removes the tray launch even when a server session fails.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public async Task ServerFailureReleasesTrayRegistrationAndSurfacesTheFailure()
        {
            // Arrange
            using var culture = new TestCultureScope();

            var runtime   = new ScriptedRuntime();
            var host      = new HardwareMonitorServiceHost(runtime, new RecordingLogger());
            var failure   = new IOException("Server session failed.");
            var ownerExit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            using var directory = new TemporaryDirectory();
            using var timeout   = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            var options = new HardwareMonitorServiceOptions { ConfigurationPath = directory.ConfigurationPath };

            // Act
            var running = host.RunAsync(options, ownerExit.Task, timeout.Token);
            var session = await runtime.NextSessionAsync(timeout.Token);

            session.RestartRequested.SetException(failure);

            // Assert
            var observed = await Assert.ThrowsExactlyAsync<IOException>(() => running.WaitAsync(timeout.Token));

            Assert.AreSame(failure, observed);
            Assert.AreEqual(1, runtime.TrayStops);
            Assert.IsFalse(ownerExit.Task.IsCompleted);
        }

        /// <summary>
        /// Verifies that invalid configuration produces a logged startup failure before either registration runs.
        /// </summary>
        [TestMethod]
        public async Task ConfiguredServiceReportsInvalidSettingsWithoutStartingTheRuntime()
        {
            // Arrange
            using var directory = new TemporaryDirectory();
            var runtime         = new ScriptedRuntime();
            var logger          = new RecordingLogger();

            File.WriteAllText(directory.ConfigurationPath, "{ unterminated");

            // Act
            var result = await Program.RunConfiguredAsync(
                directory.ConfigurationPath, runtime, logger, null, CancellationToken.None);

            // Assert
            Assert.AreEqual(1, result);
            Assert.AreEqual("Service startup", logger.Sources.Single());
            Assert.IsEmpty(runtime.BootPreferences);
            Assert.IsEmpty(runtime.TrayPorts);
            Assert.AreEqual("{ unterminated", File.ReadAllText(directory.ConfigurationPath));
        }

        /// <summary>
        /// Verifies that cancellation from an absent owner stops the configured simulated server.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public async Task ConfiguredServiceStopsWhenItsOwnerIsAlreadyAbsent()
        {
            // Arrange
            using var culture = new TestCultureScope();

            using var directory = new TemporaryDirectory();
            using var timeout   = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var runtime         = new ScriptedRuntime();
            var logger          = new RecordingLogger();

            var owner = new Program.OwnerProcessIdentity { ProcessID = int.MaxValue };

            // Act
            var running = Program.RunConfiguredAsync(directory.ConfigurationPath, runtime, logger, owner, timeout.Token);
            var session = await runtime.NextSessionAsync(timeout.Token);
            var result  = await running.WaitAsync(timeout.Token);

            // Assert
            Assert.AreEqual(0, result);
            Assert.IsTrue(session.CancellationToken.IsCancellationRequested);
            Assert.AreEqual(1, runtime.TrayStops);
            Assert.IsEmpty(logger.Sources);
        }

        /// <summary>
        /// Verifies that a runtime failure is logged and converted to the process failure code.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public async Task ConfiguredServiceReportsServerFailureAsAnExitCode()
        {
            // Arrange
            using var culture = new TestCultureScope();

            using var directory = new TemporaryDirectory();
            using var timeout   = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var runtime         = new ScriptedRuntime();
            var logger          = new RecordingLogger();

            // Act
            var running = Program.RunConfiguredAsync(directory.ConfigurationPath, runtime, logger, null, timeout.Token);
            var session = await runtime.NextSessionAsync(timeout.Token);

            session.RestartRequested.SetException(new IOException("Server initialization failed."));

            var result = await running.WaitAsync(timeout.Token);

            // Assert
            Assert.AreEqual(1, result);
            Assert.AreEqual(1, runtime.TrayStops);
            Assert.AreEqual("Service startup", logger.Sources.Single());
        }

        /// <summary>
        /// Verifies that a canceled server session returns a normal exit code and releases its tray registration.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public async Task ConfiguredServiceTreatsCancellationAsANormalStop()
        {
            // Arrange
            using var culture = new TestCultureScope();

            using var directory = new TemporaryDirectory();
            using var timeout   = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var runtime         = new ScriptedRuntime();
            var logger          = new RecordingLogger();

            // Act
            var running = Program.RunConfiguredAsync(directory.ConfigurationPath, runtime, logger, null, timeout.Token);
            var session = await runtime.NextSessionAsync(timeout.Token);

            session.RestartRequested.SetCanceled();
            var result = await running.WaitAsync(timeout.Token);

            // Assert
            Assert.AreEqual(0, result);
            Assert.AreEqual(1, runtime.TrayStops);
            Assert.IsEmpty(logger.Sources);
        }

        /// <summary>
        /// Verifies that startup uses the selected configuration path and publishes the resolved local account.
        /// </summary>
        /// <param name="useDefault">Whether startup uses the default configuration path.</param>
        /// <param name="debuggerAttached">Whether to simulate a debugger launch.</param>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(true, true)]
        public async Task StartupUsesOnePathForDiagnosticsConfigurationAndTheRuntime(bool useDefault, bool debuggerAttached)
        {
            // Arrange
            using var culture = new TestCultureScope();

            using var directory = new TemporaryDirectory();
            using var timeout   = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var runtime         = new ScriptedRuntime();
            var environment     = new StubEnvironment(runtime, directory.ConfigurationPath, debuggerAttached);
            var explicitAccount = OperatingSystem.IsWindows() ? "S-1-5-21-1000-1000-1000-1500" : "1500";
            var arguments       = useDefault
                ? Array.Empty<string>()
                : new[] { "--CONFIG", directory.ConfigurationPath, "--LOCAL-CLIENT", explicitAccount };

            // Act
            var running = Program.RunAsync(arguments, environment, timeout.Token);
            var accepted = await runtime.NextSessionAsync(timeout.Token);

            accepted.RestartRequested.SetResult(false);
            var exitCode = await running.WaitAsync(timeout.Token);

            // Assert
            Assert.AreEqual(0, exitCode);
            Assert.AreEqual(directory.ConfigurationPath, accepted.Options.ConfigurationPath);
            Assert.AreEqual(
                Path.Combine(HardwareMonitorConfigurationPaths.GetServiceLogDirectory(Path.GetDirectoryName(directory.ConfigurationPath)), "service-startup.log"),
                environment.LoggerPath);
            Assert.IsFalse(string.IsNullOrWhiteSpace(environment.PublishedAccount));
            Assert.AreEqual(environment.PublishedAccount, environment.RuntimeAccount);
            Assert.AreEqual(useDefault ? 1 : 0, environment.DefaultPathRequests);

            if (!useDefault)
            {
                Assert.AreEqual(explicitAccount, environment.PublishedAccount);
            }
        }

        /// <summary>
        /// Verifies that a failure to publish the local account is logged before any server session starts.
        /// </summary>
        [TestMethod]
        public async Task ProcessSetupFailureDoesNotComposeTheRuntime()
        {
            // Arrange
            using var directory = new TemporaryDirectory();
            var runtime         = new ScriptedRuntime();
            var environment     = new StubEnvironment(runtime, directory.ConfigurationPath, false) { FailPublish = true };
            var account         = OperatingSystem.IsWindows() ? "S-1-5-21-1000-1000-1000-1500" : "1500";

            // Act
            var exitCode = await Program.RunAsync(
                ["--config", directory.ConfigurationPath, "--local-client", account], environment, CancellationToken.None);

            // Assert
            Assert.AreEqual(1, exitCode);
            Assert.IsNull(environment.RuntimeAccount);
            CollectionAssert.AreEqual(new[] { LogLevel.Info, LogLevel.Error }, environment.Logger.Levels);
            Assert.IsEmpty(runtime.BootPreferences);
        }

        /// <summary>
        /// Verifies that the actual entry point rejects a malformed configuration path before a runtime can be created.
        /// </summary>
        [TestMethod]
        public async Task EntryPointRejectsAPathContainingNul()
        {
            // Arrange
            var arguments = new[] { "--config", "invalid\0configuration" };

            // Act
            var result = await Program.Main(arguments);

            // Assert
            Assert.AreEqual(1, result);
        }

        /// <summary>
        /// Verifies native startup diagnostics and process-only account publication using private fixture data.
        /// </summary>
        [TestMethod]
        public void ProcessEnvironmentWritesStartupLogAndPublishesOnlyTheRequestedVariable()
        {
            // Arrange
            using var directory = new TemporaryDirectory();
            var environment     = new HardwareMonitorServiceProcessEnvironment();
            var name            = "BLACKSHARP_FIXTURE_" + Guid.NewGuid().ToString("N");
            var log             = Path.Combine(Path.GetDirectoryName(directory.ConfigurationPath), "startup.log");
            var logger          = environment.CreateLogger(log);

            try
            {
                // Act
                environment.PublishLocalClient(name, "fixture-account");
                logger.Log(LogLevel.Info, "Setup", "Fixture startup log");
                var runtime = environment.CreateRuntime("fixture-account", logger);

                // Assert
                Assert.AreEqual("fixture-account", Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process));
                Assert.Contains("Fixture startup log", File.ReadAllText(log));
                Assert.IsNotNull(runtime.StartupRegistration);
            }
            finally
            {
                Environment.SetEnvironmentVariable(name, null, EnvironmentVariableTarget.Process);
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Owns a private directory for a service configuration fixture.
        /// </summary>
        private sealed class TemporaryDirectory : IDisposable
        {
            #region Constructor

            /// <summary>
            /// Creates a directory for one test.
            /// </summary>
            internal TemporaryDirectory()
            {
                _path = Directory.CreateTempSubdirectory("mosaic-service-host-").FullName;
                ConfigurationPath = Path.Combine(_path, "service.json");
            }

            #endregion

            #region Fields

            /// <summary>
            /// Stores the owned temporary directory.
            /// </summary>
            private readonly string _path;

            #endregion

            #region Properties

            /// <summary>
            /// Gets the configuration path within the temporary directory.
            /// </summary>
            internal string ConfigurationPath { get; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Dispose()
            {
                Directory.Delete(_path, true);
            }

            #endregion
        }

        /// <summary>
        /// Captures diagnostics from the host.
        /// </summary>
        private sealed class RecordingLogger : ILogger
        {
            #region Properties

            /// <summary>
            /// Gets the severity of each recorded entry.
            /// </summary>
            public List<LogLevel> Levels { get; } = new();

            /// <summary>
            /// Gets the source of each received diagnostic.
            /// </summary>
            internal List<string> Sources { get; } = new();

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Log(LogLevel level, string source, string message, Exception exception = null)
            {
                Levels.Add(level);
                Sources.Add(source);
            }

            #endregion
        }

        /// <summary>
        /// Records startup configuration, account publication, and runtime creation requests.
        /// </summary>
        private sealed class StubEnvironment : HardwareMonitorServiceProcessEnvironment
        {
            #region Constructor

            /// <summary>
            /// Selects the startup fixture and optional debugger state.
            /// </summary>
            /// <param name="runtime">The simulated runtime.</param>
            /// <param name="path">The fixture's default configuration path.</param>
            /// <param name="debuggerAttached">The simulated debugger state.</param>
            internal StubEnvironment(ScriptedRuntime runtime, string path, bool debuggerAttached)
            {
                _runtime           = runtime;
                _path              = path;
                IsDebuggerAttached = debuggerAttached;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Stores the default path for the fixture.
            /// </summary>
            private readonly string _path;

            /// <summary>
            /// Supplies simulated server sessions.
            /// </summary>
            private readonly ScriptedRuntime _runtime;

            #endregion

            #region Properties

            /// <inheritdoc/>
            internal override bool IsDebuggerAttached { get; }

            /// <summary>
            /// Gets the startup logger used by the fixture.
            /// </summary>
            internal RecordingLogger Logger { get; } = new();

            /// <summary>
            /// Gets the path passed to logger construction.
            /// </summary>
            internal string LoggerPath { get; private set; }

            /// <summary>
            /// Gets the local account passed to environment publication.
            /// </summary>
            internal string PublishedAccount { get; private set; }

            /// <summary>
            /// Gets the local account supplied to the runtime factory.
            /// </summary>
            internal string RuntimeAccount { get; private set; }

            /// <summary>
            /// Gets the number of fallback path requests.
            /// </summary>
            internal int DefaultPathRequests { get; private set; }

            /// <summary>
            /// Gets whether environment publication throws a simulated error.
            /// </summary>
            internal bool FailPublish { get; init; }

            #endregion

            #region Internal

            /// <inheritdoc/>
            internal override string GetConfigurationPath()
            {
                ++DefaultPathRequests;
                return _path;
            }

            /// <inheritdoc/>
            internal override string PrepareLogDirectory(string configurationDirectory)
            {
                return HardwareMonitorConfigurationPaths.GetServiceLogDirectory(configurationDirectory);
            }

            /// <inheritdoc/>
            internal override ILogger CreateLogger(string path)
            {
                LoggerPath = path;
                return Logger;
            }

            /// <inheritdoc/>
            internal override void PublishLocalClient(string name, string account)
            {
                if (FailPublish)
                {
                    throw new InvalidOperationException("Startup account cannot be published.");
                }

                PublishedAccount = account;
            }

            /// <inheritdoc/>
            internal override IHardwareMonitorServiceRuntime CreateRuntime(string localClient, ILogger logger)
            {
                RuntimeAccount = localClient;
                return _runtime;
            }

            #endregion
        }

        /// <summary>
        /// Records startup operations and signals each server-session request to the test.
        /// </summary>
        private sealed class ScriptedRuntime : IHardwareMonitorServiceRuntime, IHardwareMonitorServiceStartupPriorityRegistration
        {
            #region Fields

            /// <summary>
            /// Transfers session requests from the host to the test.
            /// </summary>
            private readonly Channel<Session> _sessions = Channel.CreateUnbounded<Session>();

            #endregion

            #region Properties

            /// <inheritdoc/>
            public IHardwareMonitorServiceStartupPriorityRegistration StartupRegistration => this;

            /// <summary>
            /// Gets the sequence of applied boot preferences.
            /// </summary>
            internal List<bool> BootPreferences { get; } = new();

            /// <summary>
            /// Gets the sequence of priorities passed to boot registration.
            /// </summary>
            internal List<HardwareMonitorServiceStartupPriority> BootPriorities { get; } = new();

            /// <summary>
            /// Gets the sequence of ports passed to tray registration.
            /// </summary>
            internal List<int> TrayPorts { get; } = new();

            /// <summary>
            /// Gets the number of tray removal requests.
            /// </summary>
            internal int TrayStops { get; private set; }

            /// <summary>
            /// Gets or sets whether enabling boot startup throws an authorization error.
            /// </summary>
            internal bool RejectBoot { get; init; }

            /// <summary>
            /// Gets or sets whether tray registration and cleanup throw errors.
            /// </summary>
            internal bool RejectTray { get; init; }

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
                BootPreferences.Add(enabled);
                BootPriorities.Add(priority);

                if (enabled && RejectBoot)
                {
                    throw new UnauthorizedAccessException("Boot registration was rejected.");
                }
            }

            /// <inheritdoc/>
            public void StartTray(HardwareMonitorServiceOptions options)
            {
                TrayPorts.Add(options.Port);

                if (RejectTray)
                {
                    throw new IOException("Tray registration failed.");
                }
            }

            /// <inheritdoc/>
            public void StopTray()
            {
                ++TrayStops;

                if (RejectTray)
                {
                    throw new IOException("Tray cleanup failed.");
                }
            }

            /// <inheritdoc/>
            public async Task<bool> RunServerAsync(
                HardwareMonitorServiceOptions options, CancellationToken cancellationToken)
            {
                var session = new Session(options, cancellationToken);

                _sessions.Writer.TryWrite(session);

                try
                {
                    return await session.RestartRequested.Task.WaitAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return false;
                }
            }

            #endregion

            #region Internal

            /// <summary>
            /// Waits for the host to run its next server session.
            /// </summary>
            /// <param name="cancellationToken">Cancels the wait.</param>
            /// <returns>The requested server session.</returns>
            internal ValueTask<Session> NextSessionAsync(CancellationToken cancellationToken)
            {
                return _sessions.Reader.ReadAsync(cancellationToken);
            }

            #endregion
        }

        /// <summary>
        /// Captures the settings and stop token supplied to one simulated server session.
        /// </summary>
        private sealed class Session
        {
            #region Constructor

            /// <summary>
            /// Captures the host's configuration and stop token.
            /// </summary>
            /// <param name="options">The configuration for this session.</param>
            /// <param name="cancellationToken">The server stop token.</param>
            internal Session(HardwareMonitorServiceOptions options, CancellationToken cancellationToken)
            {
                Options           = options;
                CancellationToken = cancellationToken;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the configuration for this session.
            /// </summary>
            internal HardwareMonitorServiceOptions Options { get; }

            /// <summary>
            /// Gets the stop token for this session.
            /// </summary>
            internal CancellationToken CancellationToken { get; }

            /// <summary>
            /// Gets the completion signal that returns the restart decision to the host.
            /// </summary>
            internal TaskCompletionSource<bool> RestartRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            #endregion
        }

        #endregion
    }
}
