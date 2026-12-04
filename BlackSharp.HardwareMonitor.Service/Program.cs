// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Service.Configuration;
using BlackSharp.HardwareMonitor.Service.Hosting;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Processes;
using System.Diagnostics;
using System.Globalization;
using System.Security.AccessControl;
using System.Security.Principal;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Service
{
    /// <summary>
    /// Provides the program implementation used by the hardware monitoring system.
    /// </summary>
    internal static class Program
    {
        #region Fields

        /// <summary>
        /// Defines the fixed config argument name value used by this component.
        /// </summary>
        private const string ConfigArgumentName                    = "--config";

        /// <summary>
        /// The command-line option for the authorized local account SID or UID.
        /// </summary>
        internal const string LocalClientArgumentName              = "--local-client";

        /// <summary>
        /// The environment variable name for the authorized local account SID or UID.
        /// </summary>
        private const string LocalClientEnvironmentVariable        = "BLACKSHARP_HARDWARE_MONITOR_LOCAL_CLIENT";

        /// <summary>
        /// Defines the fixed owner process ID argument name value used by this component.
        /// </summary>
        private const string OwnerProcessIDArgumentName            = "--owner-process-id";

        /// <summary>
        /// Defines the fixed owner process start identity argument name value used by this component.
        /// </summary>
        private const string OwnerProcessStartIdentityArgumentName = "--owner-process-start-identity";

        #endregion

        #region Public

        /// <summary>
        /// Starts the service and translates the console interrupt into cancellation.
        /// </summary>
        /// <param name="args">The service arguments.</param>
        /// <returns>The service exit code.</returns>
        public static async Task<int> Main(string[] args)
        {
            using var cancellation = new CancellationTokenSource();

            Console.CancelKeyPress += StopOnCancelKeyPress;

            try
            {
                return await RunAsync(args, new HardwareMonitorServiceProcessEnvironment(), cancellation.Token)
                    .ConfigureAwait(false);
            }
            finally
            {
                Console.CancelKeyPress -= StopOnCancelKeyPress;
            }

            void StopOnCancelKeyPress(object sender, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;

                cancellation.Cancel();
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Resolves the Linux UID or reads the pinned configuration directory's owner.
        /// </summary>
        /// <param name="account">The supplied account, or null to consider elevation metadata.</param>
        /// <param name="configurationDirectory">The configuration directory that supplies the fallback owner.</param>
        /// <param name="files">The descriptor-relative file service.</param>
        /// <returns>The resolved decimal UID.</returns>
        internal static string ResolveLinuxLocalClient(string account, string configurationDirectory, LinuxConfigurationFile files)
        {
            account ??= Environment.GetEnvironmentVariable("PKEXEC_UID");
            account ??= Environment.GetEnvironmentVariable("SUDO_UID");

            var user = uint.TryParse(account, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : files.GetDirectoryOwner(configurationDirectory);

            return user.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Loads the startup configuration. Resolves the local account and runs the service.
        /// </summary>
        /// <param name="args">The service arguments.</param>
        /// <param name="environment">The process environment and runtime factory.</param>
        /// <param name="cancellationToken">Stops the service host.</param>
        /// <returns>The service exit code.</returns>
        internal static async Task<int> RunAsync(
            string[] args, HardwareMonitorServiceProcessEnvironment environment, CancellationToken cancellationToken)
        {
            // Supply the explicit development path when starting under the debugger.
            if (environment.IsDebuggerAttached
             && args.Length == 0)
            {
                args =
                [
                    ConfigArgumentName,
                    environment.GetConfigurationPath(),
                ];
            }

            ILogger logWriter = null;

            try
            {
                var configurationPath      = Path.GetFullPath(GetConfigPath(args, environment));
                var configurationDirectory = Path.GetDirectoryName(configurationPath);

                var startupLogPath = Path.Combine(
                    environment.PrepareLogDirectory(configurationDirectory),
                    "service-startup.log");

                logWriter = environment.CreateLogger(startupLogPath);
                logWriter.Log(LogLevel.Info, "Service startup", "Starting the HardwareMonitor service.");

                var localClient = ResolveLocalClient(args, configurationDirectory);
                environment.PublishLocalClient(LocalClientEnvironmentVariable, localClient);

                var runtime = environment.CreateRuntime(localClient, logWriter);

                var ownerProcessIdentity =
                    TryGetOwnerProcessIdentity(args, out var parsedIdentity)
                        ? parsedIdentity
                        : null;

                return await RunConfiguredAsync(configurationPath, runtime, logWriter, ownerProcessIdentity, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return 0;
            }
            catch (Exception ex)
            {
                ReportStartupFailure(logWriter, ex);

                return 1;
            }
        }

        /// <summary>
        /// Loads the service configuration and runs the host with its configured owner.
        /// </summary>
        /// <param name="configurationPath">The service configuration file.</param>
        /// <param name="runtime">The service runtime providing registrations and server sessions.</param>
        /// <param name="logger">The startup diagnostics writer.</param>
        /// <param name="owner">The owner process to observe, or null.</param>
        /// <param name="cancellationToken">Stops the service.</param>
        /// <returns>Zero after a normal stop or cancellation; one after other failures.</returns>
        internal static async Task<int> RunConfiguredAsync(
            string configurationPath,
            IHardwareMonitorServiceRuntime runtime,
            ILogger logger,
            OwnerProcessIdentity owner,
            CancellationToken cancellationToken)
        {
            using var ownerMonitor = new CancellationTokenSource();
            Task ownerExit = null;

            try
            {
                var options = HardwareMonitorServiceOptionsFilePersistence.Load(configurationPath);
                var host    = new HardwareMonitorServiceHost(runtime, logger);

                if (owner != null)
                {
                    ownerExit = Task.Run(() => WaitForOwnerProcessExitAsync(owner, ownerMonitor.Token));
                }

                await host.RunAsync(options, ownerExit, cancellationToken).ConfigureAwait(false);

                return 0;
            }
            catch (OperationCanceledException)
            {
                return 0;
            }
            catch (Exception ex)
            {
                ReportStartupFailure(logger, ex);

                return 1;
            }
            finally
            {
                ownerMonitor.Cancel();

                if (ownerExit != null)
                {
                    await IgnoreCancellationAsync(ownerExit).ConfigureAwait(false);
                }
            }
        }

        /// <summary>
        /// Waits for the tracked owner process to exit or for monitoring to be canceled.
        /// </summary>
        /// <param name="ownerProcessIdentity">The process identifier and optional start identity.</param>
        /// <param name="monitorCancellationToken">Cancels the process wait.</param>
        /// <returns>A task that completes when the owner is gone or monitoring is canceled.</returns>
        internal static async Task WaitForOwnerProcessExitAsync(
            OwnerProcessIdentity ownerProcessIdentity,
            CancellationToken monitorCancellationToken)
        {
            try
            {
                using Process ownerProcess = Process.GetProcessById(ownerProcessIdentity.ProcessID);

                if (IsExpectedOwnerProcess(ownerProcess, ownerProcessIdentity))
                {
                    await ownerProcess.WaitForExitAsync(monitorCancellationToken).ConfigureAwait(false);
                }
            }
            catch when (monitorCancellationToken.IsCancellationRequested)
            {
            }
            catch (ArgumentException)
            {
                // The process ID no longer identifies a running process.
            }
            catch (InvalidOperationException)
            {
                // The process exited before it could be observed.
            }
        }

        /// <summary>
        /// Parses a positive owner process ID and its optional start identity.
        /// </summary>
        /// <param name="args">The service command-line arguments.</param>
        /// <param name="ownerProcessIdentity">
        /// The parsed owner process identity, or null if no valid process ID was supplied.
        /// </param>
        /// <returns>Whether a positive owner process ID was supplied.</returns>
        internal static bool TryGetOwnerProcessIdentity(string[] args, out OwnerProcessIdentity ownerProcessIdentity)
        {
            ownerProcessIdentity = null;

            if (!TryGetArgumentValue(args, OwnerProcessIDArgumentName, out var processIDText)
             || !int.TryParse(processIDText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var processID)
             || processID <= 0)
            {
                return false;
            }

            long? startIdentity = null;

            // PID reuse can attach the service lifetime to an unrelated process, so capture the optional start identity
            // when the launcher supplies it.
            if (TryGetArgumentValue(args, OwnerProcessStartIdentityArgumentName, out var startIdentityText)
             && long.TryParse(
                    startIdentityText,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var parsedStartIdentity))
            {
                startIdentity = parsedStartIdentity;
            }

            ownerProcessIdentity = new OwnerProcessIdentity
            {
                ProcessID     = processID,
                StartIdentity = startIdentity,
            };

            return true;
        }

        #endregion

        #region Private

        /// <summary>
        /// Records a startup exception or writes it to standard error if the file log is unavailable.
        /// </summary>
        /// <param name="logger">The startup logger, or null if it could not be created.</param>
        /// <param name="exception">The startup failure.</param>
        private static void ReportStartupFailure(ILogger logger, Exception exception)
        {
            const string source  = "Service startup";
            const string message = "The service terminated unexpectedly.";

            if (logger is Logger fileLogger)
            {
                if (fileLogger.TryLog(LogLevel.Error, source, message, exception))
                {
                    return;
                }
            }
            else if (logger != null)
            {
                logger.Log(LogLevel.Error, source, message, exception);

                return;
            }

            Console.Error.WriteLine(exception);
        }

        /// <summary>
        /// Selects the first configuration argument or the default path.
        /// </summary>
        /// <param name="args">The service arguments.</param>
        /// <param name="environment">The source of the default configuration path.</param>
        /// <returns>The configuration file path.</returns>
        private static string GetConfigPath(string[] args, HardwareMonitorServiceProcessEnvironment environment)
        {
            if (TryGetArgumentValue(args, ConfigArgumentName, out var configPath))
            {
                return configPath;
            }

            return environment.GetConfigurationPath();
        }

        /// <summary>
        /// Resolves the account authorized to access the local IPC endpoint.
        /// </summary>
        /// <param name="args">The service arguments.</param>
        /// <param name="configurationDirectory">The directory whose owner is used as a fallback.</param>
        /// <returns>The authorized Windows SID or decimal Linux UID.</returns>
        private static string ResolveLocalClient(string[] args, string configurationDirectory)
        {
            TryGetArgumentValue(args, LocalClientArgumentName, out var account);

            account ??= Environment.GetEnvironmentVariable(LocalClientEnvironmentVariable);

            if (PlatformOperatingSystem.IsWindows())
            {
                if (!string.IsNullOrWhiteSpace(account))
                {
                    return new SecurityIdentifier(account).Value;
                }

                using var identity = WindowsIdentity.GetCurrent();
                if (!identity.IsSystem || !Directory.Exists(configurationDirectory))
                {
                    return identity.User.Value;
                }

                return new DirectoryInfo(configurationDirectory).GetAccessControl(AccessControlSections.Owner)
                    .GetOwner(typeof(SecurityIdentifier)).Value;
            }

            if (PlatformOperatingSystem.IsLinux())
            {
                return ResolveLinuxLocalClient(account, configurationDirectory, LinuxConfigurationFile.Native);
            }

            throw new PlatformNotSupportedException("Local service authentication is supported on Windows and Linux.");
        }

        /// <summary>
        /// Processes ignore cancellation async for the program component.
        /// </summary>
        /// <param name="task">The task used by the operation.</param>
        /// <returns>The value produced by ignore cancellation async.</returns>
        private static async Task IgnoreCancellationAsync(Task task)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        /// <summary>
        /// Determines whether expected owner process.
        /// </summary>
        /// <param name="ownerProcess">The owner process used by the operation.</param>
        /// <param name="ownerProcessIdentity">The owner process identity used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsExpectedOwnerProcess(Process ownerProcess, OwnerProcessIdentity ownerProcessIdentity)
        {
            if (!ownerProcessIdentity.StartIdentity.HasValue)
            {
                return true;
            }

            return !ProcessStartIdentity.TryGet(ownerProcess, out var actualStartIdentity)
                || actualStartIdentity == ownerProcessIdentity.StartIdentity.Value;
        }

        /// <summary>
        /// Finds the first case-insensitive match for an argument with a following value.
        /// </summary>
        /// <param name="args">The service command-line arguments.</param>
        /// <param name="argumentName">The switch to look for.</param>
        /// <param name="value">The value following the switch, or an empty string when absent.</param>
        /// <returns>Whether the switch and a following value were found.</returns>
        private static bool TryGetArgumentValue(string[] args, string argumentName, out string value)
        {
            // Compare the switches that have a following argument available.
            for (int index = 0; index < args.Length - 1; ++index)
            {
                if (string.Equals(args[index], argumentName, StringComparison.OrdinalIgnoreCase))
                {
                    value = args[index + 1];

                    return true;
                }
            }

            value = string.Empty;

            return false;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Identifies an owner process by its process ID and optional start identity.
        /// </summary>
        internal sealed class OwnerProcessIdentity
        {
            #region Properties

            /// <summary>
            /// Gets or sets the process identifier.
            /// </summary>
            public int   ProcessID     { get; init; }

            /// <summary>
            /// Gets or sets the start identity.
            /// </summary>
            public long? StartIdentity { get; init; }

            #endregion
        }

        #endregion
    }
}
