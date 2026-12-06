// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.Service.Configuration;
using BlackSharp.HardwareMonitor.Service.Startup;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Configuration;
using BlackSharp.HardwareMonitoring.Backend.BlackSharp.Factories;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Service.Backends;
using BlackSharp.HardwareMonitoring.Service.Hosting;
using System.Diagnostics.CodeAnalysis;

namespace BlackSharp.HardwareMonitor.Service.Hosting
{
    /// <summary>
    /// Manages the host's desktop registration and creates authenticated server sessions.
    /// </summary>
    internal sealed class HardwareMonitorServiceRuntime : IHardwareMonitorServiceRuntime
    {
        #region Constructor

        /// <summary>
        /// Creates startup registrations for the authorized local account.
        /// </summary>
        /// <param name="localClient">The authorized Windows SID or numeric Linux UID.</param>
        /// <param name="logger">The service startup log.</param>
        /// <param name="trayRegistration">The tray startup registration, or null for the current platform.</param>
        internal HardwareMonitorServiceRuntime(
            string localClient, ILogger logger, HardwareMonitorTrayStartupRegistration trayRegistration = null)
        {
            _localClient        = localClient;
            _trayRegistration   = trayRegistration ?? new HardwareMonitorTrayStartupRegistration(logger);
            StartupRegistration = new HardwareMonitorServiceStartupRegistration(localClient);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the account allowed to connect to the local service listener.
        /// </summary>
        private readonly string _localClient;

        /// <summary>
        /// Tracks the desktop launch registered for this service instance.
        /// </summary>
        private readonly HardwareMonitorTrayStartupRegistration _trayRegistration;

        #endregion

        #region Properties

        /// <inheritdoc/>
        public IHardwareMonitorServiceStartupPriorityRegistration StartupRegistration { get; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public void StartTray(HardwareMonitorServiceOptions options)
        {
            _trayRegistration.Start(options.ConfigurationPath, options.Port, options.UseTLS);
        }

        /// <inheritdoc/>
        public void StopTray()
        {
            _trayRegistration.Stop();
        }

        /// <inheritdoc/>
        [ExcludeFromCodeCoverage]
        public async Task<bool> RunServerAsync(HardwareMonitorServiceOptions options, CancellationToken cancellationToken)
        {
            using var listener = HardwareMonitorLocalTransport.Listen(options.Port, _localClient);

            return await RunServerSessionAsync(options, listener, [new BlackSharpHardwareMonitorBackendFactory()], cancellationToken)
                .ConfigureAwait(false);
        }

        #endregion

        #region Internal

        /// <summary>
        /// Runs a server session with the provided listener and hardware backends.
        /// </summary>
        /// <param name="options">The options for the server session.</param>
        /// <param name="listener">The caller-owned local listener.</param>
        /// <param name="backendFactories">The factories for the monitored hardware.</param>
        /// <param name="cancellationToken">Stops the server session.</param>
        /// <returns>Whether a restart was requested.</returns>
        internal async Task<bool> RunServerSessionAsync(
            HardwareMonitorServiceOptions options,
            IHardwareMonitorLocalListener listener,
            IEnumerable<IHardwareMonitorBackendFactory> backendFactories,
            CancellationToken cancellationToken)
        {
            var configurationDirectory = Path.GetDirectoryName(options.ConfigurationPath);
            var remoteUpdateStatusPath = HardwareMonitorConfigurationPaths.GetRemoteUpdateStatusPath(configurationDirectory);
            var optionsPersistence     = new HardwareMonitorServiceOptionsFilePersistence(options.ConfigurationPath);

            using var server = new HardwareMonitorTcpServer(
                options,
                backendFactories,
                listener,
                optionsPersistence,
                StartupRegistration,
                new HardwareMonitorRemoteUpdateLauncher(remoteUpdateStatusPath, CreateUpdateProduct()));

            using var settingsWatcher = new FileSystemWatcher(configurationDirectory, HardwareMonitorConfigurationPaths.SettingsFileName)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite,
            };

            // Atomic saves replace the settings file and may be reported as a rename or creation.
            settingsWatcher.Changed += OnSettingsChanged;
            settingsWatcher.Created += OnSettingsChanged;
            settingsWatcher.Deleted += OnSettingsChanged;
            settingsWatcher.Renamed += OnSettingsChanged;
            settingsWatcher.EnableRaisingEvents = true;

            server.RefreshInheritedLanguage();
            await server.RunAsync(cancellationToken).ConfigureAwait(false);

            return server.RestartRequested;

            void OnSettingsChanged(object sender, FileSystemEventArgs e)
            {
                server.RefreshInheritedLanguage();
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates the product metadata for remote MOSAIC updates.
        /// </summary>
        /// <returns>The repository and executable identifiers used to find an update.</returns>
        private static ApplicationUpdateProduct CreateUpdateProduct()
        {
            return new ApplicationUpdateProduct
            {
                ApplicationAssemblyName   = HardwareMonitorUpdateDefaults.ApplicationAssemblyName,
                ApplicationExecutableName = HardwareMonitorUpdateDefaults.ApplicationExecutableName,
                Owner                     = HardwareMonitorUpdateDefaults.RepositoryOwner,
                ProductToken              = HardwareMonitorUpdateDefaults.ProductToken,
                Repository                = HardwareMonitorUpdateDefaults.RepositoryName,
                ServiceAssemblyName       = HardwareMonitorUpdateDefaults.ServiceAssemblyName,
                ServiceExecutableName     = HardwareMonitorUpdateDefaults.ServiceExecutableName,
                UpdaterAssemblyName       = HardwareMonitorUpdateDefaults.UpdaterAssemblyName,
                UpdaterExecutableName     = HardwareMonitorUpdateDefaults.UpdaterExecutableName,
            };
        }

        #endregion
    }
}
