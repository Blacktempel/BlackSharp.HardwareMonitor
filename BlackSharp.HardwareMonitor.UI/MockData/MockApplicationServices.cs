// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.MVVM.Dialogs;
using BlackSharp.MVVM.Theming;

namespace BlackSharp.HardwareMonitor.UI.MockData
{
    /// <summary>
    /// Keeps the settings-directory command inert in the designer.
    /// </summary>
    internal sealed class MockSettingsDirectoryService : ISettingsDirectoryService
    {
        #region Public

        /// <inheritdoc/>
        public bool TryOpen()
        {
            return true;
        }

        #endregion
    }

    /// <summary>
    /// Provides the mock application restart service implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class MockApplicationRestartService : IApplicationRestartService
    {
        #region Public

        /// <inheritdoc/>
        public Task<bool> ConfirmRestartAsync()
        {
            return Task.FromResult(false);
        }

        /// <inheritdoc/>
        public Task<bool> ConfirmFullResetAsync()
        {
            return Task.FromResult(false);
        }

        /// <inheritdoc/>
        public bool TryRestart()
        {
            return false;
        }

        /// <inheritdoc/>
        public bool TryRestartForFullReset()
        {
            return false;
        }

        #endregion
    }

    /// <summary>
    /// Provides the mock application theme service implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class MockApplicationThemeService : IApplicationThemeService
    {
        #region Properties

        /// <inheritdoc/>
        public ApplicationThemeMode ThemeMode { get; private set; } = ApplicationThemeMode.System;

        #endregion

        #region Public

        /// <inheritdoc/>
        public void SetThemeMode(ApplicationThemeMode themeMode)
        {
            ThemeMode = themeMode;
        }

        #endregion
    }

    /// <summary>
    /// Provides the mock application update service implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class MockApplicationUpdateService : IApplicationUpdateService
    {
        #region Public

        /// <inheritdoc/>
        public Task<ApplicationUpdateResult> CheckForUpdateAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(new ApplicationUpdateResult(false, string.Empty));
        }

        /// <inheritdoc/>
        public void StartUpdate()
        {
        }

        #endregion
    }

    /// <summary>
    /// Provides the mock confirmation dialog service implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class MockConfirmationDialogService : IConfirmationDialogService
    {
        #region Public

        /// <inheritdoc/>
        public bool Confirm(string title, string message)
        {
            return false;
        }

        #endregion
    }

    /// <summary>
    /// Provides the mock connection dialog service implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class MockConnectionDialogService : IConnectionDialogService
    {
        #region Public

        /// <inheritdoc/>
        public Task<HardwareMonitorConnectionProfile> ShowAsync(
            HardwareMonitorConnectionProfile profile,
            bool isNew,
            HardwareMonitorSessionViewModel session,
            IHardwareMonitorClientFactory clientFactory)
        {
            return Task.FromResult<HardwareMonitorConnectionProfile>(null);
        }

        #endregion
    }

    /// <summary>
    /// Provides the mock hardware export service implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class MockHardwareExportService : IHardwareExportService
    {
        #region Public

        /// <inheritdoc/>
        public Task<HardwareExportOptions> SelectOptionsAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult<HardwareExportOptions>(null);
        }

        /// <inheritdoc/>
        public Task<string> SelectSensorRecordingFolderAsync(CancellationToken cancellationToken)
            => Task.FromResult<string>(null);

        /// <inheritdoc/>
        public Task<bool> SaveExportAsync(
            HardwareExportOptions options,
            SensorScreenshotExportRequest screenshotRequest,
            IHardwareExportSource source,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(false);
        }

        #endregion
    }

    /// <summary>
    /// Creates mock hardware monitor client instances from the available platform data.
    /// </summary>
    internal sealed class MockHardwareMonitorClientFactory : IHardwareMonitorClientFactory
    {
        #region Constructor

        /// <summary>
        /// Initializes a mock client factory with optional designer-only visual states.
        /// </summary>
        /// <param name="includeDesignerPresentation">Whether generated snapshots should show designer-only visual states.</param>
        public MockHardwareMonitorClientFactory(bool includeDesignerPresentation = false)
        {
            _includeDesignerPresentation = includeDesignerPresentation;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Indicates whether generated snapshots include designer-only visual states.
        /// </summary>
        private readonly bool _includeDesignerPresentation;

        #endregion

        #region Public

        /// <inheritdoc/>
        public IConfigurableHardwareMonitorClient Create(
            HardwareMonitorConnectionOptions connectionOptions,
            HardwareMonitorSubscriptionOptions subscriptionOptions)
        {
            var isLocal       = HardwareMonitorHost.IsLoopback(connectionOptions?.Host);
            var isUnavailable = string.Equals(
                connectionOptions?.Host,
                "windows-test.invalid",
                StringComparison.OrdinalIgnoreCase);

            var systemName      = isUnavailable ? "Windows Test" : isLocal ? "Local workstation" : "Linux server";
            var operatingSystem = isUnavailable || isLocal ? "Microsoft Windows 11 Pro" : "Ubuntu 24.04 LTS";
            var accessRole      = isLocal ? HardwareMonitorAccessRole.Local : HardwareMonitorAccessRole.Administrator;
            var failureMessage  = isUnavailable ? "The test system is unavailable." : null;
            var client          = new MockHardwareMonitorClient(
                connectionOptions,
                systemName,
                operatingSystem,
                accessRole,
                failureMessage,
                _includeDesignerPresentation);

            if (subscriptionOptions != null)
            {
                client.IncludeHiddenSensors = subscriptionOptions.IncludeHiddenSensors;
                client.HardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(subscriptionOptions.HardwareOptions);
                client.RediscoveryInterval  = subscriptionOptions.RediscoveryInterval;
                client.UpdateInterval       = subscriptionOptions.UpdateInterval;
            }

            return client;
        }

        #endregion
    }

    /// <summary>
    /// Provides the mock hardware monitor font service implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class MockHardwareMonitorFontService : IHardwareMonitorFontService
    {
        #region Fields

        /// <summary>
        /// Stores the known font families entries used by this component.
        /// </summary>
        private static readonly IReadOnlyList<string> FontFamilies =
        [
            "Segoe UI",
            "Arial",
            "Consolas",
        ];

        #endregion

        #region Properties

        /// <inheritdoc/>
        public string GlobalFontFamily { get; set; } = "Segoe UI";

        /// <inheritdoc/>
        public double GlobalFontSize { get; set; } = HardwareMonitorSettings.DefaultFontSize;

        #endregion

        #region Public

        /// <inheritdoc/>
        public IReadOnlyList<string> GetSystemFontFamilies()
        {
            return FontFamilies;
        }

        #endregion
    }

    /// <summary>
    /// Provides the mock hardware monitor settings store implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class MockHardwareMonitorSettingsStore :
        IHardwareMonitorConnectionOptionsStore,
        IHardwareMonitorSettingsStore
    {
        #region Public

        /// <inheritdoc/>
        public void Save(HardwareMonitorSettings settings)
        {
        }

        /// <inheritdoc/>
        public void SaveConnectionOptions(HardwareMonitorConnectionOptions connectionOptions)
        {
        }

        #endregion
    }

    /// <summary>
    /// Provides the mock remote update client implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class MockRemoteUpdateClient : IRemoteUpdateClient
    {
        #region Public

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> CancelAsync(string jobID, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                new RemoteUpdateStatus
                {
                    JobID   = jobID,
                    State   = RemoteUpdateJobState.Canceled,
                    Message = "The update was canceled.",
                });
        }

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> CheckAsync(bool repair, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                new RemoteUpdateStatus
                {
                    State            = RemoteUpdateJobState.UpdateAvailable,
                    Message          = "Version 1.4.0 is available.",
                    CurrentVersion   = "1.3.2",
                    AvailableVersion = "1.4.0",
                    Repair           = repair,
                });
        }

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> GetStatusAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                new RemoteUpdateStatus
                {
                    State           = RemoteUpdateJobState.Completed,
                    Message         = "The update completed successfully.",
                    ProgressPercent = 100,
                });
        }

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> StartAsync(
            string clientRequestID,
            bool repair,
            CancellationToken cancellationToken,
            int userCancellationTimeoutSeconds = 30)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                new RemoteUpdateStatus
                {
                    ClientRequestID = clientRequestID,
                    State           = RemoteUpdateJobState.Completed,
                    Message         = "The update completed successfully.",
                    ProgressPercent = 100,
                    Repair          = repair,
                });
        }

        #endregion
    }

    /// <summary>
    /// Creates mock remote update client instances from the available platform data.
    /// </summary>
    internal sealed class MockRemoteUpdateClientFactory : IRemoteUpdateClientFactory
    {
        #region Public

        /// <inheritdoc/>
        public IRemoteUpdateClient Create(HardwareMonitorConnectionOptions connectionOptions)
        {
            return new MockRemoteUpdateClient();
        }

        #endregion
    }

    /// <summary>
    /// Provides the mock settings dialog service implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class MockSettingsDialogService : ISettingsDialogService
    {
        #region Public

        /// <inheritdoc/>
        public void Dispose()
        {
        }

        /// <inheritdoc/>
        public void Show(MainWindowViewModel mainWindowViewModel)
        {
        }

        #endregion
    }
}
