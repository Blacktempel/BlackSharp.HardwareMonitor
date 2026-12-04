// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Extensions;
using BlackSharp.Core.IO;
using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Client.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Processes;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using BlackSharp.HardwareMonitoring.Contracts.Reporting;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Manages the local service process and its connection settings.
    /// </summary>
    public sealed class HardwareMonitorLocalServiceManager :
        IHardwareMonitorLocalServiceManager,
        IHardwareMonitorConnectionOptionsStore,
        IDisposable
    {
        #region Constructor

        /// <summary>
        /// Loads or creates service settings and initializes the local IPC connection options.
        /// </summary>
        /// <param name="configurationDirectory">The settings directory, or null or whitespace to use the default.</param>
        /// <param name="serviceExecutableBaseName">The base name of the service executable.</param>
        /// <param name="requireElevation">Whether to request elevation when launching the service.</param>
        /// <param name="defaultServiceLanguage">An explicit language for new settings. Null or whitespace inherits the application language.</param>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="serviceExecutableBaseName"/> is invalid.
        /// </exception>
        public HardwareMonitorLocalServiceManager(
            string configurationDirectory,
            string serviceExecutableBaseName = HardwareMonitorUpdateDefaults.ServiceExecutableBaseName,
            bool requireElevation = true,
            string defaultServiceLanguage = null)
            : this(configurationDirectory, LocalServiceRuntime.Instance, serviceExecutableBaseName, requireElevation, defaultServiceLanguage)
        {
        }

        /// <summary>
        /// Loads the service settings for the supplied process and IPC runtime.
        /// </summary>
        /// <param name="configurationDirectory">The settings directory, or null or whitespace to use the default.</param>
        /// <param name="runtime">The local process and IPC operations.</param>
        /// <param name="serviceExecutableBaseName">The base name of the service executable.</param>
        /// <param name="requireElevation">Whether to request elevation when launching the service.</param>
        /// <param name="defaultServiceLanguage">An explicit language for new settings. Null or whitespace inherits the application language.</param>
        internal HardwareMonitorLocalServiceManager(
            string configurationDirectory,
            ILocalServiceRuntime runtime,
            string serviceExecutableBaseName = HardwareMonitorUpdateDefaults.ServiceExecutableBaseName,
            bool requireElevation = true,
            string defaultServiceLanguage = null)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));

            _configDirectory = string.IsNullOrWhiteSpace(configurationDirectory)
                ? HardwareMonitorStoragePaths.GetConfigurationDirectory()
                : Path.GetFullPath(configurationDirectory);

            _configPath     = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(_configDirectory);
            Directory.CreateDirectory(HardwareMonitorConfigurationPaths.GetLogDirectory(_configDirectory));

            _serviceOptions = TryLoadServiceOptions(_configPath)
                ?? new HardwareMonitorServiceOptions { Language = defaultServiceLanguage?.Trim() ?? string.Empty };

            _serviceExecutableBaseName = string.IsNullOrWhiteSpace(serviceExecutableBaseName)
                ? throw new ArgumentException("A service executable base name is required.", nameof(serviceExecutableBaseName))
                : serviceExecutableBaseName.Trim();

            _requireElevation = requireElevation;

            ConnectionOptions = CreateConnectionOptions(_serviceOptions);

            SaveServiceOptions(_serviceOptions);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the fixed owner process ID argument name value used by this component.
        /// </summary>
        private const string OwnerProcessIDArgumentName                = "--owner-process-id";

        /// <summary>
        /// Defines the fixed owner process start identity argument name value used by this component.
        /// </summary>
        private const string OwnerProcessStartIdentityArgumentName     = "--owner-process-start-identity";

        /// <summary>
        /// Defines the fixed Linux shell executable path value used by this component.
        /// </summary>
        private const string LinuxShellExecutablePath                  = "/bin/sh";

        /// <summary>
        /// Defines the fixed policy kit executable path value used by this component.
        /// </summary>
        private const string PolicyKitExecutablePath                   = "/usr/bin/pkexec";

        /// <summary>
        /// Defines the fixed policy kit open file limit command value used by this component.
        /// </summary>
        private const string PolicyKitOpenFileLimitCommand             = "ulimit -S -n 1024 && exec \"$@\"";

        /// <summary>
        /// Defines the maximum duration allowed for managed process exit timeout milliseconds.
        /// </summary>
        private const int ManagedProcessExitTimeoutMilliseconds       = 5000;

        /// <summary>
        /// Defines the maximum duration allowed for policy kit service startup timeout milliseconds.
        /// </summary>
        private const int PolicyKitServiceStartupTimeoutMilliseconds  = 30000;

        /// <summary>
        /// Defines the maximum duration allowed for service shutdown request timeout milliseconds.
        /// </summary>
        private const int ServiceShutdownRequestTimeoutMilliseconds   = 1500;

        /// <summary>
        /// Stores the shared service json options state used across component instances.
        /// </summary>
        private static readonly JsonSerializerOptions s_serviceJsonOptions = new()
        {
            WriteIndented = true,
            Converters    = { new JsonStringEnumConverter() },
        };

        /// <summary>
        /// Stores the config directory state associated with this instance.
        /// </summary>
        private readonly string               _configDirectory;

        /// <summary>
        /// Stores the config path state associated with this instance.
        /// </summary>
        private readonly string               _configPath;

        /// <summary>
        /// Stores the require elevation state associated with this instance.
        /// </summary>
        private readonly bool                 _requireElevation;

        /// <summary>
        /// Stores the service executable base name state associated with this instance.
        /// </summary>
        private readonly string               _serviceExecutableBaseName;

        /// <summary>
        /// Supplies the executable directory, process operations and service IPC streams.
        /// </summary>
        private readonly ILocalServiceRuntime _runtime;

        /// <summary>
        /// Stores the service options state associated with this instance.
        /// </summary>
        private HardwareMonitorServiceOptions _serviceOptions;

        /// <summary>
        /// Stores the disposed state associated with this instance.
        /// </summary>
        private bool                          _disposed;

        /// <summary>
        /// Stores the last initial probe duration milliseconds state associated with this instance.
        /// </summary>
        private long?                         _lastInitialProbeDurationMilliseconds;

        /// <summary>
        /// Defines the expected size of last probe attempt count.
        /// </summary>
        private int                           _lastProbeAttemptCount;

        /// <summary>
        /// Defines the maximum duration allowed for last probe connect timeout milliseconds.
        /// </summary>
        private long?                         _lastProbeConnectTimeoutMilliseconds;

        /// <summary>
        /// Stores the last process start duration milliseconds state associated with this instance.
        /// </summary>
        private long?                         _lastProcessStartDurationMilliseconds;

        /// <summary>
        /// Stores the last reachable wait duration milliseconds state associated with this instance.
        /// </summary>
        private long?                         _lastReachableWaitDurationMilliseconds;

        /// <summary>
        /// Stores the last startup duration milliseconds state associated with this instance.
        /// </summary>
        private long?                         _lastStartupDurationMilliseconds;

        /// <summary>
        /// Stores the last managed process exit code state associated with this instance.
        /// </summary>
        private int?                          _lastManagedProcessExitCode;

        /// <summary>
        /// Stores the managed process state associated with this instance.
        /// </summary>
        private IManagedServiceProcess        _managedProcess;

        /// <summary>
        /// Stores the managed process became reachable state associated with this instance.
        /// </summary>
        private bool                          _managedProcessBecameReachable;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the connection options.
        /// </summary>
        public HardwareMonitorConnectionOptions ConnectionOptions { get; private set; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public bool CanManageConnection(HardwareMonitorConnectionOptions connectionOptions)
        {
            if (connectionOptions?.UseLocalTransport != true)
            {
                return false;
            }

            var currentServiceOptions = TryLoadServiceOptions(_configPath)
                ?? _serviceOptions;

            var canManage = connectionOptions.Port == currentServiceOptions.Port;

            if (canManage)
            {
                ConnectionOptions = CreateConnectionOptions(currentServiceOptions);
            }

            return canManage;
        }

        /// <summary>
        /// Ensures started async.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by ensure started async.</returns>
        public async Task EnsureStartedAsync(CancellationToken cancellationToken)
        {
            await EnsureStartedAsync(ConnectionOptions, cancellationToken) .ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public async Task EnsureStartedAsync(
            HardwareMonitorConnectionOptions connectionOptions,
            CancellationToken cancellationToken)
        {
            var startupStopwatch       = Stopwatch.StartNew();
            var initialProbeStopwatch  = Stopwatch.StartNew();
            var reachableWaitStopwatch = new Stopwatch();

            _lastProbeAttemptCount               = 0;
            _lastProbeConnectTimeoutMilliseconds = null;
            _lastManagedProcessExitCode           = null;

            if (await CanConnectAsync(connectionOptions, cancellationToken).ConfigureAwait(false))
            {
                _managedProcessBecameReachable = true;

                initialProbeStopwatch.Stop();
                startupStopwatch.Stop();

                _lastInitialProbeDurationMilliseconds  = TimeSpanExtensions.ToDurationMilliseconds(initialProbeStopwatch.Elapsed);
                _lastProcessStartDurationMilliseconds  = null;
                _lastReachableWaitDurationMilliseconds = 0;
                _lastStartupDurationMilliseconds       = TimeSpanExtensions.ToDurationMilliseconds(startupStopwatch.Elapsed);

                return;
            }

            initialProbeStopwatch.Stop();

            _lastInitialProbeDurationMilliseconds = TimeSpanExtensions.ToDurationMilliseconds(initialProbeStopwatch.Elapsed);

            var processStartStopwatch = Stopwatch.StartNew();

            StartServiceProcess();

            processStartStopwatch.Stop();

            _lastProcessStartDurationMilliseconds = TimeSpanExtensions.ToDurationMilliseconds(processStartStopwatch.Elapsed);

            reachableWaitStopwatch.Start();

            // Wait for the newly started helper to accept connections, cleaning it up if cancellation wins the race.
            try
            {
                if (await WaitUntilReachableAsync(
                        PolicyKitServiceStartupTimeoutMilliseconds,
                        connectionOptions,
                        cancellationToken).ConfigureAwait(false))
                {
                    CompleteSuccessfulStartupTiming(startupStopwatch, reachableWaitStopwatch);

                    return;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                RequestUnreachableManagedProcessShutdown();

                throw;
            }

            RequestUnreachableManagedProcessShutdown();

            reachableWaitStopwatch.Stop();
            startupStopwatch.Stop();

            _lastReachableWaitDurationMilliseconds = TimeSpanExtensions.ToDurationMilliseconds(reachableWaitStopwatch.Elapsed);
            _lastStartupDurationMilliseconds       = TimeSpanExtensions.ToDurationMilliseconds(startupStopwatch.Elapsed);

            if (_lastManagedProcessExitCode.HasValue)
            {
                throw new InvalidOperationException(
                    "Hardware monitor service exited before it became reachable " +
                    "with exit code " +
                    _lastManagedProcessExitCode.Value.ToString(CultureInfo.InvariantCulture) +
                    ".");
            }

            throw new TimeoutException("Hardware monitor service did not become reachable.");
        }

        /// <inheritdoc/>
        public HardwareMonitorClientTimingDiagnostics CreateTimingDiagnostics()
        {
            return new HardwareMonitorClientTimingDiagnostics
            {
                LastLocalServiceInitialProbeDurationMilliseconds  = _lastInitialProbeDurationMilliseconds,
                LastLocalServiceProbeAttemptCount                 = _lastProbeAttemptCount,
                LastLocalServiceProbeConnectTimeoutMilliseconds   = _lastProbeConnectTimeoutMilliseconds,
                LastLocalServiceProcessStartDurationMilliseconds  = _lastProcessStartDurationMilliseconds,
                LastLocalServiceReachableWaitDurationMilliseconds = _lastReachableWaitDurationMilliseconds,
                LastLocalServiceStartupDurationMilliseconds       = _lastStartupDurationMilliseconds,
            };
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            try
            {
                var currentServiceOptions = TryLoadServiceOptions(_configPath) ?? _serviceOptions;

                // A boot-registered service is system-owned and must remain available after this UI process exits.
                if (!currentServiceOptions.KeepServiceRunningOnExit
                  && !currentServiceOptions.StartWithOperatingSystem
                  && (_managedProcessBecameReachable || _managedProcess != null))
                {
                    RequestServiceShutdown();

                    // The owner-process monitor handles startup races where the service is not yet reachable.
                    // Never kill the process here: it may already own the loaded kernel driver.
                    if (_managedProcessBecameReachable)
                    {
                        WaitForManagedProcessExit();
                    }
                }
            }
            finally
            {
                // Release process handles regardless of shutdown policy or stop failures.
                ReleaseManagedProcess();
            }
        }

        /// <inheritdoc/>
        public void SaveConnectionOptions(HardwareMonitorConnectionOptions connectionOptions)
        {
            if (connectionOptions?.UseLocalTransport != true
             || !TryGetLocalServiceHost(connectionOptions.Host, out var serviceHost))
            {
                return;
            }

            var serviceConnectionOptions = connectionOptions?.Clone() ?? new HardwareMonitorConnectionOptions();

            serviceConnectionOptions.Host = serviceHost;

            // Clear the token from the saved IPC connection options.
            serviceConnectionOptions.AuthenticationToken = string.Empty;

            ConnectionOptions = serviceConnectionOptions;

            _serviceOptions = TryLoadServiceOptions(_configPath) ?? _serviceOptions;

            ApplyConnectionOptionsToServiceOptions(serviceConnectionOptions, _serviceOptions);

            SaveServiceOptions(_serviceOptions);
        }

        #endregion

        #region Private

        /// <summary>
        /// Applies connection options to service options.
        /// </summary>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <param name="serviceOptions">The service options used by the operation.</param>
        private static void ApplyConnectionOptionsToServiceOptions(
            HardwareMonitorConnectionOptions connectionOptions,
            HardwareMonitorServiceOptions serviceOptions)
        {
            if (connectionOptions == null || serviceOptions == null)
            {
                return;
            }

            if (!serviceOptions.AllowRemoteConnections)
            {
                // Preserve an explicit remote bind address when remote connections are enabled.
                serviceOptions.Host = connectionOptions.Host;
            }

            serviceOptions.Port   = connectionOptions.Port;
            serviceOptions.UseTLS = connectionOptions.UseTLS;
        }

        /// <summary>
        /// Opens the local IPC endpoint and checks the protocol version in its Hello response.
        /// </summary>
        /// <param name="connectionOptions">The endpoint options, or null to use the current options.</param>
        /// <param name="cancellationToken">Cancels the connection probe.</param>
        /// <returns>
        /// A task containing <see langword="true"/> for a compatible response or <see langword="false"/> for a failed probe.
        /// </returns>
        /// <exception cref="OperationCanceledException">The supplied cancellation token is signaled during the probe.</exception>
        private async Task<bool> CanConnectAsync(
            HardwareMonitorConnectionOptions connectionOptions,
            CancellationToken cancellationToken)
        {
            connectionOptions ??= ConnectionOptions;

            ++_lastProbeAttemptCount;

            _lastProbeConnectTimeoutMilliseconds =
                TryGetLocalhostConnectTimeout(connectionOptions.Host, out var timeoutMilliseconds)
                    ? timeoutMilliseconds
                    : null;

            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(2));

                using var stream = await _runtime.ConnectAsync(connectionOptions.Port, timeout.Token)
                    .ConfigureAwait(false);

                await HardwareMonitorProtocolStream.WriteMessageAsync(stream, new HelloProtocolMessage { RequestID = 1 }, timeout.Token)
                    .ConfigureAwait(false);

                var response = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, timeout.Token).ConfigureAwait(false);

                return response is HelloResultProtocolMessage helloResult
                    && helloResult.Capabilities?.ProtocolVersion == HardwareMonitorProtocolDefaults.ProtocolVersion;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Creates IPC connection options from the service port, loopback host and TLS setting.
        /// </summary>
        /// <param name="serviceOptions">The current service settings.</param>
        /// <returns>The local IPC connection options.</returns>
        private static HardwareMonitorConnectionOptions CreateConnectionOptions(HardwareMonitorServiceOptions serviceOptions)
        {
            var connectionHost = HardwareMonitorHost.TryGetLoopbackAddress(serviceOptions.Host, out var loopbackAddress)
                    ? loopbackAddress
                    : IPAddress.Loopback.ToString();

            return new HardwareMonitorConnectionOptions
            {
                Host                = connectionHost,
                Port                = serviceOptions.Port,
                UseLocalTransport   = true,
                UseTLS              = serviceOptions.UseTLS,
            };
        }

        /// <summary>
        /// Processes quote argument for the hardware monitor local service manager component.
        /// </summary>
        /// <param name="value">The value to use for quote argument.</param>
        /// <returns>The value produced by quote argument.</returns>
        private static string QuoteArgument(string value)
        {
            return $"\"{value.Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
        }

        /// <summary>
        /// Saves service options.
        /// </summary>
        /// <param name="options">The options that control the operation.</param>
        private void SaveServiceOptions(HardwareMonitorServiceOptions options)
        {
            Directory.CreateDirectory(_configDirectory);

            var json = JsonSerializer.Serialize(options, s_serviceJsonOptions);

            FileUtilities.WriteAllTextAtomic(_configPath, json);

            if (!PlatformOperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(_configPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }

        /// <summary>
        /// Builds the service arguments from the settings path, owner process identity and Windows account SID.
        /// </summary>
        /// <returns>The service command-line arguments.</returns>
        private string[] CreateServiceProcessArgumentValues()
        {
            var arguments = new List<string>
            {
                "--config",
                _configPath,
                OwnerProcessIDArgumentName,
                Environment.ProcessId.ToString(CultureInfo.InvariantCulture),
            };

            var localClientIdentifier = _runtime.GetLocalClientIdentifier();

            if (!string.IsNullOrEmpty(localClientIdentifier))
            {
                arguments.Add("--local-client");
                arguments.Add(localClientIdentifier);
            }

            using Process process = Process.GetCurrentProcess();

            if (ProcessStartIdentity.TryGet(process, out var startIdentity))
            {
                arguments.Add(OwnerProcessStartIdentityArgumentName);
                arguments.Add(startIdentity.ToString(CultureInfo.InvariantCulture));
            }

            return arguments.ToArray();
        }

        /// <summary>
        /// Processes request service shutdown for the hardware monitor local service manager component.
        /// </summary>
        private void RequestServiceShutdown()
        {
            try
            {
                using var timeoutSource = new CancellationTokenSource(ServiceShutdownRequestTimeoutMilliseconds);

                RequestServiceShutdownAsync(timeoutSource.Token)
                    .GetAwaiter()
                    .GetResult();
            }
            catch
            {
            }
        }

        /// <summary>
        /// Opens the managed service's IPC endpoint and sends a shutdown request.
        /// </summary>
        /// <param name="cancellationToken">Cancels the connection or request.</param>
        /// <returns>A task that represents the shutdown request.</returns>
        private async Task RequestServiceShutdownAsync(CancellationToken cancellationToken)
        {
            var connectionOptions = ConnectionOptions;

            if (!CanManageConnection(connectionOptions))
            {
                return;
            }

            using var stream = await _runtime.ConnectAsync(connectionOptions.Port, cancellationToken)
                .ConfigureAwait(false);

            await TryRequestServiceShutdownAsync(stream, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Sends Hello and requests shutdown when the service accepts the session.
        /// </summary>
        /// <param name="stream">The connected IPC stream.</param>
        /// <param name="cancellationToken">Cancels protocol reads and writes.</param>
        /// <returns>A task containing whether the service accepted the shutdown request.</returns>
        private static async Task<bool> TryRequestServiceShutdownAsync(
            Stream stream,
            CancellationToken cancellationToken)
        {
            var hello = new HelloProtocolMessage
            {
                RequestID = 1,
            };

            await HardwareMonitorProtocolStream.WriteMessageAsync(stream, hello, cancellationToken).ConfigureAwait(false);

            var helloResponse = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken).ConfigureAwait(false);

            if (helloResponse is not HelloResultProtocolMessage)
            {
                return false;
            }

            var request = new ShutdownServiceProtocolMessage
            {
                RequestID = 2,
            };

            await HardwareMonitorProtocolStream.WriteMessageAsync(stream, request, cancellationToken).ConfigureAwait(false);

            var response = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken).ConfigureAwait(false);

            return response is CommandResultProtocolMessage { Result: { IsSuccess: true } };
        }

        /// <summary>
        /// Processes complete successful startup timing for the hardware monitor local service manager component.
        /// </summary>
        /// <param name="startupStopwatch">The startup stopwatch used by the operation.</param>
        /// <param name="reachableWaitStopwatch">The reachable wait stopwatch used by the operation.</param>
        private void CompleteSuccessfulStartupTiming(Stopwatch startupStopwatch, Stopwatch reachableWaitStopwatch)
        {
            _managedProcessBecameReachable = true;

            reachableWaitStopwatch.Stop();
            startupStopwatch.Stop();

            _lastReachableWaitDurationMilliseconds = TimeSpanExtensions.ToDurationMilliseconds(reachableWaitStopwatch.Elapsed);
            _lastStartupDurationMilliseconds       = TimeSpanExtensions.ToDurationMilliseconds(startupStopwatch.Elapsed);
        }

        /// <summary>
        /// Processes release managed process for the hardware monitor local service manager component.
        /// </summary>
        private void ReleaseManagedProcess()
        {
            _managedProcess?.Dispose();

            _managedProcess = null;
        }

        /// <summary>
        /// Waits briefly for a managed service to finish its own cleanup.
        /// </summary>
        private void WaitForManagedProcessExit()
        {
            // The service may still be discovering hardware when the UI closes. Its process must stay alive until
            // the monitor disposes the driver and removes the extracted file.
            var process = _managedProcess;

            if (process == null)
            {
                return;
            }

            try
            {
                if (!process.HasExited)
                {
                    process.WaitForExit(ManagedProcessExitTimeoutMilliseconds);
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// Requests shutdown if a started service has not yet passed the reachability probe.
        /// </summary>
        private void RequestUnreachableManagedProcessShutdown()
        {
            if (_managedProcessBecameReachable || _managedProcess == null)
            {
                return;
            }

            // If the listener is not ready yet, the services owner-process monitor will still shut it down
            // after the UI exits. Killing it here could leave the driver loaded and its extracted file locked.
            RequestServiceShutdown();
        }

        /// <summary>
        /// Starts service process.
        /// </summary>
        /// <exception cref="FileNotFoundException">Thrown when the operation cannot be completed.</exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the object is not in a state that permits this operation.
        /// </exception>
        private void StartServiceProcess()
        {
            var baseDirectory                = _runtime.ExecutableDirectory;
            var windowsServiceExecutablePath = Path.Combine(baseDirectory, _serviceExecutableBaseName + ".exe");
            var linuxServiceExecutablePath   = Path.Combine(baseDirectory, _serviceExecutableBaseName);
            var serviceAssemblyPath          = Path.Combine(baseDirectory, _serviceExecutableBaseName + ".dll");
            var serviceArgumentValues        = CreateServiceProcessArgumentValues();
            var serviceArguments             = string.Join(" ", serviceArgumentValues.Select(QuoteArgument));

            // Prefer the platform-specific apphost and fall back to launching the managed assembly through dotnet.
            ProcessStartInfo startInfo;

            if (_runtime.Platform == LocalServicePlatform.Linux)
            {
                string serviceCommand;
                var serviceCommandArguments = new List<string>();

                if (File.Exists(serviceAssemblyPath))
                {
                    serviceCommand = GetDotnetHostPath();
                    serviceCommandArguments.Add(serviceAssemblyPath);
                }
                else if (File.Exists(linuxServiceExecutablePath))
                {
                    serviceCommand = linuxServiceExecutablePath;
                }
                else
                {
                    throw new FileNotFoundException(
                        "Hardware monitor service executable was not found.",
                        serviceAssemblyPath);
                }

                serviceCommandArguments.AddRange(serviceArgumentValues);

                if (_requireElevation)
                {
                    startInfo = CreateLinuxServiceStartInfo(baseDirectory, serviceCommand, serviceCommandArguments);
                }
                else
                {
                    startInfo = new ProcessStartInfo
                    {
                        FileName         = serviceCommand,
                        UseShellExecute  = false,
                        WorkingDirectory = baseDirectory,
                    };

                    // Add each service command argument as its own entry.
                    foreach (var argument in serviceCommandArguments)
                    {
                        startInfo.ArgumentList.Add(argument);
                    }
                }
            }
            else if (File.Exists(windowsServiceExecutablePath))
            {
                startInfo = new ProcessStartInfo
                {
                    FileName        = windowsServiceExecutablePath,
                    Arguments       = serviceArguments,
                    UseShellExecute = true,
                    WindowStyle     = ProcessWindowStyle.Hidden,
                };
            }
            else if (File.Exists(serviceAssemblyPath))
            {
                startInfo = new ProcessStartInfo
                {
                    FileName        = "dotnet",
                    Arguments       = $"{QuoteArgument(serviceAssemblyPath)} {serviceArguments}",
                    UseShellExecute = true,
                    WindowStyle     = ProcessWindowStyle.Hidden,
                };
            }
            else
            {
                throw new FileNotFoundException(
                    "Hardware monitor service executable was not found.",
                    windowsServiceExecutablePath);
            }

            if (_runtime.Platform == LocalServicePlatform.Windows && _requireElevation)
            {
                startInfo.Verb = "runas";
            }

            var process = _runtime.Start(startInfo);

            if (process == null)
            {
                throw new InvalidOperationException("Hardware monitor service process could not be started.");
            }

            var previousProcess = _managedProcess;

            _managedProcess                = process;
            _managedProcessBecameReachable = false;
            _lastManagedProcessExitCode    = null;

            previousProcess?.Dispose();
        }

        /// <summary>
        /// Creates Linux service start info.
        /// </summary>
        /// <param name="workingDirectory">The working directory used by the operation.</param>
        /// <param name="serviceCommand">The service command used by the operation.</param>
        /// <param name="serviceArguments">The service arguments used by the operation.</param>
        /// <returns>A new Linux service start info instance.</returns>
        /// <exception cref="FileNotFoundException">Thrown when the operation cannot be completed.</exception>
        private ProcessStartInfo CreateLinuxServiceStartInfo(
            string workingDirectory,
            string serviceCommand,
            IReadOnlyList<string> serviceArguments)
        {
            if (!_runtime.PolicyKitAvailable)
            {
                throw new FileNotFoundException(
                    "PolicyKit is required to start the Linux hardware monitor service.",
                    PolicyKitExecutablePath);
            }

            var startInfo = new ProcessStartInfo
            {
                FileName         = LinuxShellExecutablePath,
                UseShellExecute  = false,
                WorkingDirectory = workingDirectory,
            };

            // Affected pkexec versions scan every descriptor below RLIMIT_NOFILE.
            // Configure the child-shell command to set its soft descriptor limit to 1024.
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add(PolicyKitOpenFileLimitCommand);
            startInfo.ArgumentList.Add("blacksharp-pkexec");
            startInfo.ArgumentList.Add(PolicyKitExecutablePath);
            startInfo.ArgumentList.Add("--keep-cwd");
            startInfo.ArgumentList.Add("--disable-internal-agent");
            startInfo.ArgumentList.Add(serviceCommand);

            // Append the service arguments to the PolicyKit command.
            foreach (var argument in serviceArguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            return startInfo;
        }

        /// <summary>
        /// Attempts to get managed process exit code.
        /// </summary>
        /// <param name="exitCode">When this method returns, contains the exit code result.</param>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        private bool TryGetManagedProcessExitCode(out int exitCode)
        {
            exitCode = 0;

            var process = _managedProcess;

            if (process == null)
            {
                return false;
            }

            try
            {
                if (!process.HasExited)
                {
                    return false;
                }

                exitCode = process.ExitCode;
                _lastManagedProcessExitCode = exitCode;

                return true;
            }
            catch
            {
                // Process state can become unavailable between HasExited and ExitCode during teardown.
                return false;
            }
        }

        /// <summary>
        /// Waits for until reachable async.
        /// </summary>
        /// <param name="timeoutMilliseconds">The timeout milliseconds used by the operation.</param>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private async Task<bool> WaitUntilReachableAsync(
            int timeoutMilliseconds,
            HardwareMonitorConnectionOptions connectionOptions,
            CancellationToken cancellationToken)
        {
            var clock = _runtime.Clock;
            var start = clock.GetTimestamp();
            var timeout = TimeSpan.FromMilliseconds(timeoutMilliseconds);

            // Probe the local service endpoint repeatedly, checking for process exit after each failed probe.
            while (clock.GetElapsedTime(start) < timeout)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (await CanConnectAsync(connectionOptions, cancellationToken).ConfigureAwait(false))
                {
                    return true;
                }

                if (TryGetManagedProcessExitCode(out _))
                {
                    return false;
                }

                await Task.Delay(250, cancellationToken).ConfigureAwait(false);
            }

            return false;
        }

        /// <summary>
        /// Retrieves dotnet host path.
        /// </summary>
        /// <returns>The requested dotnet host path.</returns>
        private static string GetDotnetHostPath()
        {
            const string SystemDotnetHostPath = "/usr/bin/dotnet";

            if (File.Exists(SystemDotnetHostPath))
            {
                return SystemDotnetHostPath;
            }

            try
            {
                using var process = Process.GetCurrentProcess();
                var processPath   = process.MainModule?.FileName;

                if (!string.IsNullOrWhiteSpace(processPath)
                 && string.Equals(Path.GetFileName(processPath), "dotnet", StringComparison.Ordinal))
                {
                    return processPath;
                }
            }
            catch
            {
            }

            return "dotnet";
        }

        /// <summary>
        /// Attempts to load service options.
        /// </summary>
        /// <param name="path">The platform path identifying the target resource.</param>
        /// <returns>The value produced by try load service options.</returns>
        private static HardwareMonitorServiceOptions TryLoadServiceOptions(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return null;
            }

            try
            {
                var options =
                    JsonSerializer.Deserialize<HardwareMonitorServiceOptions>(
                        File.ReadAllText(path),
                        s_serviceJsonOptions);

                return options;
            }
            catch
            {
                // A malformed or concurrently replaced file is treated as unavailable service configuration.
            }

            return null;
        }

        /// <summary>
        /// Attempts to get local service host.
        /// </summary>
        /// <param name="host">The host used by the operation.</param>
        /// <param name="serviceHost">When this method returns, contains the service host result.</param>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        private static bool TryGetLocalServiceHost(string host, out string serviceHost)
        {
            return HardwareMonitorHost.TryGetLoopbackAddress(host, out serviceHost);
        }

        /// <summary>
        /// Attempts to get localhost connect timeout.
        /// </summary>
        /// <param name="host">The host used by the operation.</param>
        /// <param name="timeoutMilliseconds">
        /// When this method returns, contains the timeout milliseconds result.
        /// </param>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        private static bool TryGetLocalhostConnectTimeout(string host, out int timeoutMilliseconds)
        {
            if (TryGetLocalServiceHost(host, out _))
            {
                timeoutMilliseconds = HardwareMonitorProtocolDefaults.LocalhostConnectTimeoutMilliseconds;

                return true;
            }

            timeoutMilliseconds = 0;

            return false;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Identifies the process launch convention of the current platform.
        /// </summary>
        internal enum LocalServicePlatform
        {
            /// <summary>
            /// Selects Windows apphost and elevation handling.
            /// </summary>
            Windows,

            /// <summary>
            /// Selects Linux apphost and PolicyKit handling.
            /// </summary>
            Linux,

            /// <summary>
            /// Uses the fallback managed executable resolution.
            /// </summary>
            Other,
        }

        /// <summary>
        /// Supplies the local process and IPC operations used by this service manager.
        /// </summary>
        internal interface ILocalServiceRuntime
        {
            #region Properties

            /// <summary>
            /// Gets the directory containing the service apphost or managed assembly.
            /// </summary>
            string ExecutableDirectory { get; }

            /// <summary>
            /// Gets the service process launch convention.
            /// </summary>
            LocalServicePlatform Platform { get; }

            /// <summary>
            /// Gets whether the PolicyKit executable path exists.
            /// </summary>
            bool PolicyKitAvailable { get; }

            /// <summary>
            /// Gets the monotonic clock used to track the startup timeout.
            /// </summary>
            TimeProvider Clock { get; }

            #endregion

            #region Public

            /// <summary>
            /// Retrieves the Windows account SID used to authorize the local client.
            /// </summary>
            /// <returns>The current account SID on Windows, or null on another platform.</returns>
            string GetLocalClientIdentifier();

            /// <summary>
            /// Opens the local IPC stream for the specified service port.
            /// </summary>
            /// <param name="port">The port identifying the local service's IPC endpoint.</param>
            /// <param name="cancellationToken">Cancels the connection attempt.</param>
            /// <returns>The connected stream.</returns>
            Task<Stream> ConnectAsync(int port, CancellationToken cancellationToken);

            /// <summary>
            /// Launches a service process with the specified configuration.
            /// </summary>
            /// <param name="startInfo">The executable and its arguments.</param>
            /// <returns>An owned process handle, or null when no process was started.</returns>
            IManagedServiceProcess Start(ProcessStartInfo startInfo);

            #endregion
        }

        /// <summary>
        /// Provides status and lifetime operations for the managed service process.
        /// </summary>
        internal interface IManagedServiceProcess : IDisposable
        {
            #region Properties

            /// <summary>
            /// Gets whether the process exited.
            /// </summary>
            bool HasExited { get; }

            /// <summary>
            /// Gets the terminated process's exit code.
            /// </summary>
            int ExitCode { get; }

            #endregion

            #region Public

            /// <summary>
            /// Waits for the process to exit or the timeout to elapse.
            /// </summary>
            /// <param name="timeoutMilliseconds">The maximum wait in milliseconds.</param>
            void WaitForExit(int timeoutMilliseconds);

            #endregion
        }

        /// <summary>
        /// Opens the actual local IPC transport and starts the configured service process.
        /// </summary>
        private sealed class LocalServiceRuntime : ILocalServiceRuntime
        {
            #region Constructor

            /// <summary>
            /// Initializes the stateless process and transport adapter.
            /// </summary>
            private LocalServiceRuntime()
            {
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the process and transport adapter used by default.
            /// </summary>
            public static LocalServiceRuntime Instance { get; } = new();

            /// <inheritdoc/>
            public string ExecutableDirectory => AppContext.BaseDirectory;

            /// <inheritdoc/>
            public LocalServicePlatform Platform => PlatformOperatingSystem.IsWindows()
                ? LocalServicePlatform.Windows
                : PlatformOperatingSystem.IsLinux() ? LocalServicePlatform.Linux : LocalServicePlatform.Other;

            /// <inheritdoc/>
            public bool PolicyKitAvailable => File.Exists(PolicyKitExecutablePath);

            /// <inheritdoc/>
            public TimeProvider Clock => TimeProvider.System;

            #endregion

            #region Public

            /// <inheritdoc/>
            public string GetLocalClientIdentifier()
            {
                if (!PlatformOperatingSystem.IsWindows())
                {
                    return null;
                }

                using var identity = WindowsIdentity.GetCurrent();

                return identity.User.Value;
            }

            /// <inheritdoc/>
            public Task<Stream> ConnectAsync(int port, CancellationToken cancellationToken)
            {
                return HardwareMonitorLocalTransport.ConnectAsync(port, cancellationToken);
            }

            /// <inheritdoc/>
            public IManagedServiceProcess Start(ProcessStartInfo startInfo)
            {
                var process = Process.Start(startInfo);

                return process != null ? new ManagedServiceProcess(process) : null;
            }

            #endregion
        }

        /// <summary>
        /// Owns the process object returned by the service launch.
        /// </summary>
        private sealed class ManagedServiceProcess : IManagedServiceProcess
        {
            #region Constructor

            /// <summary>
            /// Takes ownership of the service process object.
            /// </summary>
            /// <param name="process">The process object used for status queries.</param>
            public ManagedServiceProcess(Process process)
            {
                _process = process;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Holds the service process and its operating-system handle.
            /// </summary>
            private readonly Process _process;

            #endregion

            #region Properties

            /// <inheritdoc/>
            public bool HasExited => _process.HasExited;

            /// <inheritdoc/>
            public int ExitCode => _process.ExitCode;

            #endregion

            #region Public

            /// <inheritdoc/>
            public void WaitForExit(int timeoutMilliseconds)
            {
                _process.WaitForExit(timeoutMilliseconds);
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                _process.Dispose();
            }

            #endregion
        }

        #endregion
    }
}
