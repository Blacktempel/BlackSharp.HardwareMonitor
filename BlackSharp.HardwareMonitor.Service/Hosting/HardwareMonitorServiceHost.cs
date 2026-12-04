// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Service.Configuration;
using BlackSharp.HardwareMonitor.Service.Startup;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.Service.Hosting
{
    /// <summary>
    /// Applies service configuration across restarts and tracks the service lifetime.
    /// </summary>
    internal sealed class HardwareMonitorServiceHost
    {
        #region Constructor

        /// <summary>
        /// Initializes the host with the service runtime and startup log.
        /// </summary>
        /// <param name="runtime">The runtime for startup registrations and server sessions.</param>
        /// <param name="logger">The log for registration failures.</param>
        internal HardwareMonitorServiceHost(IHardwareMonitorServiceRuntime runtime, ILogger logger)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _logger  = logger  ?? throw new ArgumentNullException(nameof(logger));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Records startup-policy rejections and tray registration failures.
        /// </summary>
        private readonly ILogger _logger;

        /// <summary>
        /// Provides server sessions and startup registrations.
        /// </summary>
        private readonly IHardwareMonitorServiceRuntime _runtime;

        #endregion

        #region Internal

        /// <summary>
        /// Runs a server session. A restart request reloads the settings and starts another session.
        /// </summary>
        /// <param name="options">The initial options and configuration file path.</param>
        /// <param name="ownerExit">The owner process wait, or null for a service with no owner process.</param>
        /// <param name="cancellationToken">Stops the service.</param>
        /// <returns>A task that completes after the server session and tray registration have been released.</returns>
        internal async Task RunAsync(
            HardwareMonitorServiceOptions options,
            Task ownerExit,
            CancellationToken cancellationToken)
        {
            using var lifetime     = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            using var ownerMonitor = new CancellationTokenSource();
            var configurationPath  = options.ConfigurationPath;
            var ownerMonitorTask   = Task.CompletedTask;

            try
            {
                ApplyStartupSettings(options);
                ownerMonitorTask = ownerExit == null ? Task.CompletedTask : MonitorOwnerExitAsync();

                bool restartRequested;

                // Run a server session for each loaded configuration and reload settings on restart.
                do
                {
                    TryStartTrayCompanion(options);

                    restartRequested = await _runtime.RunServerAsync(options, lifetime.Token).ConfigureAwait(false);

                    if (restartRequested && !lifetime.IsCancellationRequested)
                    {
                        var reloaded = HardwareMonitorServiceOptionsFilePersistence.Load(configurationPath);

                        ApplyStartupSettings(reloaded);
                        Volatile.Write(ref options, reloaded);
                    }
                }
                while (restartRequested && !lifetime.IsCancellationRequested);
            }
            finally
            {
                ownerMonitor.Cancel();

                try
                {
                    await ownerMonitorTask.ConfigureAwait(false);
                }
                finally
                {
                    TryStopTrayCompanion();
                }
            }

            async Task MonitorOwnerExitAsync()
            {
                try
                {
                    await ownerExit.WaitAsync(ownerMonitor.Token).ConfigureAwait(false);

                    var currentOptions = Volatile.Read(ref options);

                    if (!ownerMonitor.IsCancellationRequested
                     && !currentOptions.KeepServiceRunningOnExit
                     && !currentOptions.StartWithOperatingSystem)
                    {
                        lifetime.Cancel();
                    }
                }
                catch (OperationCanceledException) when (ownerMonitor.IsCancellationRequested)
                {
                }
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Applies the saved boot preference and service language.
        /// </summary>
        /// <param name="options">The current service configuration.</param>
        private void ApplyStartupSettings(HardwareMonitorServiceOptions options)
        {
            var persistence = new HardwareMonitorServiceOptionsFilePersistence(options.ConfigurationPath);

            var rejection = HardwareMonitorStartupPolicy.Apply(
                _runtime.StartupRegistration,
                options,
                persistence);

            if (rejection != null)
            {
                _logger.Log(
                    LogLevel.Error,
                    "Operating-system startup",
                    "Operating-system startup was disabled because the installation is not protected. " +
                    "Install the service in an administrator/root-owned directory.",
                    rejection);
            }

            options.Language = persistence.ApplyLanguage(options.Language);
        }

        /// <summary>
        /// Starts the tray registration and logs any registration failure.
        /// </summary>
        /// <param name="options">The service options for the tray registration.</param>
        private void TryStartTrayCompanion(HardwareMonitorServiceOptions options)
        {
            try
            {
                _runtime.StartTray(options);
            }
            catch (Exception ex)
            {
                _logger.Log(LogLevel.Error, "Tray startup", "The tray companion could not be started.", ex);
            }
        }

        /// <summary>
        /// Removes the tray launch and logs any cleanup failure.
        /// </summary>
        private void TryStopTrayCompanion()
        {
            try
            {
                _runtime.StopTray();
            }
            catch (Exception ex)
            {
                _logger.Log(LogLevel.Error, "Tray cleanup", "The tray companion could not be stopped.", ex);
            }
        }

        #endregion
    }
}
