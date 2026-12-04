// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Prepares the launch state for the desktop application or its tray companion.
    /// </summary>
    internal sealed class HardwareMonitorClientStartup
    {
        #region Constructor

        /// <summary>
        /// Creates startup state for the installed desktop application.
        /// </summary>
        public HardwareMonitorClientStartup()
            : this(new DesktopRuntime())
        {
        }

        /// <summary>
        /// Creates startup state with operations provided by the current process.
        /// </summary>
        /// <param name="runtime">The runtime for desktop startup.</param>
        internal HardwareMonitorClientStartup(IDesktopRuntime runtime)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Supplies process and operating-system operations for desktop startup.
        /// </summary>
        private readonly IDesktopRuntime _runtime;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the parsed desktop launch options.
        /// </summary>
        public HardwareMonitorLaunchOptions LaunchOptions { get; private set; } = HardwareMonitorLaunchOptions.Empty;

        /// <summary>
        /// Gets the local service endpoint for tray startup.
        /// </summary>
        public HardwareMonitorTrayLaunchOptions TrayLaunchOptions { get; private set; }

        /// <summary>
        /// Gets the failure message from an attempted full reset, if any.
        /// </summary>
        public string FullResetError { get; private set; }

        #endregion

        #region Public

        /// <summary>
        /// Processes an optional full reset, parses the desktop launch options and starts Avalonia.
        /// </summary>
        /// <param name="args">The application command-line arguments.</param>
        /// <returns>Whether startup succeeded.</returns>
        public bool TryStartApplication(string[] args)
        {
            TrayLaunchOptions = null;
            FullResetError    = null;

            args = ApplyFullReset(args);

            try
            {
                LaunchOptions = HardwareMonitorLaunchOptions.Parse(args);
                _runtime.RunDesktop(LaunchOptions.FrameworkArguments.ToArray(), null);

                return true;
            }
            catch (Exception ex)
            {
                try
                {
                    var logWriter = new HardwareMonitorExceptionLogWriter(
                        HardwareMonitorConfigurationPaths.GetLogDirectory(_runtime.ConfigurationDirectory));
                    logWriter.WriteUnhandledException("Application startup", ex, true);
                }
                catch
                {
                    Console.Error.WriteLine(ex);
                }

                return false;
            }
        }

        /// <summary>
        /// Starts the tray when local settings permit it and the current desktop session is available.
        /// </summary>
        /// <param name="args">The non-secret service endpoint arguments.</param>
        /// <returns>Whether the tray started or its launch was skipped.</returns>
        public bool TryStartTray(string[] args)
        {
            try
            {
                TrayLaunchOptions = HardwareMonitorTrayLaunchOptions.Parse(args);

                if (!_runtime.CanWriteConfiguration())
                {
                    return true;
                }

                var configurationDirectory = Path.GetDirectoryName(TrayLaunchOptions.ConfigurationPath);
                var settingsPath           = HardwareMonitorConfigurationPaths.GetSettingsPath(configurationDirectory);
                var settings               = new HardwareMonitorSettingsFileStore(settingsPath).TryLoad();

                if (settings?.EnableTrayIcon == false)
                {
                    return true;
                }

                // The lease prevents a second instance from entering the desktop lifetime.
                using var instanceLease = _runtime.TryAcquireTrayLease();

                if (instanceLease == null)
                {
                    WriteTrayLog(LogLevel.Info, "Another tray companion already owns this desktop session.");

                    return true;
                }

                _runtime.RunDesktop(Array.Empty<string>(), settings?.Language ?? Culture.GetSystemDefaultName());

                return true;
            }
            catch (Exception ex)
            {
                try
                {
                    WriteTrayLog(LogLevel.Error, "The tray companion terminated during startup.", ex);
                }
                catch
                {
                    Console.Error.WriteLine(ex);
                }

                return false;
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Removes full-reset arguments and records any failure from validating or completing the reset.
        /// </summary>
        /// <param name="args">The incoming command-line arguments.</param>
        /// <returns>Arguments for the desktop launch, or an empty array if the reset arguments are invalid.</returns>
        private string[] ApplyFullReset(string[] args)
        {
            int parentProcessID;

            try
            {
                args = HardwareMonitorFullReset.ConsumeArguments(args, out parentProcessID);
            }
            catch (Exception ex)
            {
                FullResetError = ex.Message;

                return Array.Empty<string>();
            }

            if (parentProcessID > 0)
            {
                try
                {
                    _runtime.CompleteFullReset(parentProcessID);
                }
                catch (Exception ex)
                {
                    FullResetError = ex.Message;
                }
            }

            return args;
        }

        /// <summary>
        /// Writes a tray startup entry at the configured minimum log level.
        /// </summary>
        /// <param name="level">The entry severity.</param>
        /// <param name="message">The startup status or failure message.</param>
        /// <param name="exception">The exception associated with a failed launch, if any.</param>
        private void WriteTrayLog(LogLevel level, string message, Exception exception = null)
        {
            var configurationDirectory = TrayLaunchOptions == null
                ? _runtime.ConfigurationDirectory
                : Path.GetDirectoryName(TrayLaunchOptions.ConfigurationPath);

            var loggingLevel = TrayLaunchOptions == null
                ? LogLevel.Error
                : HardwareMonitorTrayLogLevelReader.Read(TrayLaunchOptions.ConfigurationPath);

            var logger = new Logger(
                Path.Combine(HardwareMonitorConfigurationPaths.GetLogDirectory(configurationDirectory), Client.TrayLogFileName),
                loggingLevel);

            logger.Log(level, "Tray startup", message, exception);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Supplies the process operations required to start the desktop or tray lifetime.
        /// </summary>
        internal interface IDesktopRuntime
        {
            #region Properties

            /// <summary>
            /// Gets the installed application's configuration directory.
            /// </summary>
            string ConfigurationDirectory { get; }

            #endregion

            #region Public

            /// <summary>
            /// Checks whether the application can write to its configuration directory.
            /// </summary>
            /// <returns>Whether a temporary write succeeded.</returns>
            bool CanWriteConfiguration();

            /// <summary>
            /// Attempts to acquire the single-instance tray lease.
            /// </summary>
            /// <returns>The owned lease, or <see langword="null"/> if another tray holds it.</returns>
            IDisposable TryAcquireTrayLease();

            /// <summary>
            /// Waits for the previous process and completes the requested local reset.
            /// </summary>
            /// <param name="parentProcessID">The process that requested the reset.</param>
            void CompleteFullReset(int parentProcessID);

            /// <summary>
            /// Starts the desktop application with the specified arguments.
            /// </summary>
            /// <param name="frameworkArgs">The arguments forwarded to the Avalonia lifetime.</param>
            /// <param name="cultureName">The culture to set, or <see langword="null"/> to keep the current culture.</param>
            void RunDesktop(string[] frameworkArgs, string cultureName);

            #endregion
        }

        /// <summary>
        /// Uses the installed application directory, desktop lease and Avalonia startup.
        /// </summary>
        private sealed class DesktopRuntime : IDesktopRuntime
        {
            #region Properties

            /// <inheritdoc/>
            public string ConfigurationDirectory => HardwareMonitorStoragePaths.GetConfigurationDirectory();

            #endregion

            #region Public

            /// <inheritdoc/>
            public bool CanWriteConfiguration()
            {
                return HardwareMonitorStoragePaths.TryCheckWriteAccess(out _);
            }

            /// <inheritdoc/>
            public IDisposable TryAcquireTrayLease()
            {
                return HardwareMonitorTrayInstanceLease.TryAcquire();
            }

            /// <inheritdoc/>
            public void CompleteFullReset(int parentProcessID)
            {
                HardwareMonitorFullReset.Complete(parentProcessID);
            }

            /// <inheritdoc/>
            public void RunDesktop(string[] frameworkArgs, string cultureName)
            {
                if (cultureName != null)
                {
                    // Static XAML resources use the selected culture as the application loads.
                    Culture.SetCurrent(cultureName);
                }

                Client.BuildAvaloniaApp().StartWithClassicDesktopLifetime(frameworkArgs);
            }

            #endregion
        }

        #endregion
    }
}
