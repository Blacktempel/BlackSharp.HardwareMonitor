// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.MVVM.Theming;

namespace BlackSharp.HardwareMonitor.MVVM.Tests
{
    /// <summary>
    /// Provides isolated application services for settings view-model tests.
    /// </summary>
    internal sealed class SettingsWindowTestServices :
        IApplicationRestartService,
        IApplicationThemeService,
        IApplicationUpdateService,
        IHardwareExportService,
        IHardwareMonitorConnectionOptionsStore,
        IHardwareMonitorFontService,
        IHardwareMonitorSettingsStore,
        ISettingsDialogService
    {
        #region Properties

        /// <inheritdoc/>
        public ApplicationThemeMode ThemeMode { get; private set; }

        /// <inheritdoc/>
        public string GlobalFontFamily { get; set; } = "System";

        /// <inheritdoc/>
        public double GlobalFontSize { get; set; } = HardwareMonitorSettings.DefaultFontSize;

        /// <summary>
        /// Gets or sets whether restart confirmation is accepted.
        /// </summary>
        public bool ConfirmRestartResult { get; set; }

        /// <summary>
        /// Gets or sets whether restarting succeeds.
        /// </summary>
        public bool TryRestartResult { get; set; } = true;

        /// <summary>
        /// Gets the number of application restart attempts.
        /// </summary>
        public int RestartCount { get; private set; }

        /// <summary>
        /// Gets or sets whether full-reset confirmation is accepted.
        /// </summary>
        public bool ConfirmFullResetResult { get; set; }

        /// <summary>
        /// Gets or sets an optional pending confirmation used to test modal command behavior.
        /// </summary>
        public Task<bool> PendingFullResetConfirmation { get; set; }

        /// <summary>
        /// Gets or sets whether the full-reset replacement starts successfully.
        /// </summary>
        public bool TryRestartForFullResetResult { get; set; } = true;

        /// <summary>
        /// Gets the number of full-reset confirmation requests.
        /// </summary>
        public int FullResetConfirmationCount { get; private set; }

        /// <summary>
        /// Gets the number of full-reset restart attempts.
        /// </summary>
        public int FullResetRestartCount { get; private set; }

        /// <summary>
        /// Gets the number of saved settings snapshots.
        /// </summary>
        public int SaveCount { get; private set; }

        /// <summary>
        /// Gets or sets a simulated settings persistence failure.
        /// </summary>
        public Exception SaveException { get; set; }

        /// <summary>
        /// Gets the number of settings-dialog presentations.
        /// </summary>
        public int ShowCount { get; private set; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task<bool> ConfirmRestartAsync()
        {
            return Task.FromResult(ConfirmRestartResult);
        }

        /// <inheritdoc/>
        public Task<bool> ConfirmFullResetAsync()
        {
            ++FullResetConfirmationCount;

            return PendingFullResetConfirmation ?? Task.FromResult(ConfirmFullResetResult);
        }

        /// <inheritdoc/>
        public Task<ApplicationUpdateResult> CheckForUpdateAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(new ApplicationUpdateResult(false, string.Empty));
        }

        /// <inheritdoc/>
        public void Dispose()
        {
        }

        /// <inheritdoc/>
        public IReadOnlyList<string> GetSystemFontFamilies()
        {
            return new[] { "System", "Test Font" };
        }

        /// <inheritdoc/>
        public void Save(HardwareMonitorSettings settings)
        {
            ++SaveCount;

            if (SaveException != null)
            {
                throw SaveException;
            }
        }

        /// <inheritdoc/>
        public void SaveConnectionOptions(
            BlackSharp.HardwareMonitoring.Contracts.Configuration.HardwareMonitorConnectionOptions connectionOptions)
        {
        }

        /// <inheritdoc/>
        public Task<string> SelectSensorRecordingFolderAsync(CancellationToken cancellationToken)
            => Task.FromResult<string>(null);

        /// <inheritdoc/>
        public Task<HardwareExportOptions> SelectOptionsAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<HardwareExportOptions>(null);
        }

        /// <inheritdoc/>
        public Task<bool> SaveExportAsync(
            HardwareExportOptions options,
            SensorScreenshotExportRequest screenshotRequest,
            IHardwareExportSource source,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(false);
        }

        /// <inheritdoc/>
        public void SetThemeMode(ApplicationThemeMode themeMode)
        {
            ThemeMode = themeMode;
        }

        /// <inheritdoc/>
        public void Show(MainWindowViewModel mainWindowViewModel)
        {
            ++ShowCount;
        }

        /// <inheritdoc/>
        public void StartUpdate()
        {
        }

        /// <inheritdoc/>
        public bool TryRestart()
        {
            ++RestartCount;

            return TryRestartResult;
        }

        /// <inheritdoc/>
        public bool TryRestartForFullReset()
        {
            ++FullResetRestartCount;

            return TryRestartForFullResetResult;
        }

        #endregion
    }
}
