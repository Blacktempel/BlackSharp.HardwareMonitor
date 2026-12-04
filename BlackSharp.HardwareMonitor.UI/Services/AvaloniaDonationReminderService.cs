// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Displays the optional donation reminder according to the persisted reminder schedule.
    /// </summary>
    internal sealed class AvaloniaDonationReminderService
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="AvaloniaDonationReminderService"/> class.
        /// </summary>
        /// <param name="settings">The application settings that hold the reminder state.</param>
        /// <param name="settingsStore">The settings store used to persist the reminder state.</param>
        /// <param name="logWriter">The log writer used to record reminder failures.</param>
        /// <param name="dialogService">The dialog service used to present the reminder.</param>
        public AvaloniaDonationReminderService(
            HardwareMonitorSettings           settings,
            IHardwareMonitorSettingsStore     settingsStore,
            HardwareMonitorExceptionLogWriter logWriter,
            IDonationDialogService            dialogService)
        {
            _settings      = settings      ?? throw new ArgumentNullException(nameof(settings     ));
            _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
            _logWriter     = logWriter     ?? throw new ArgumentNullException(nameof(logWriter    ));
            _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the donation dialog service associated with this instance.
        /// </summary>
        private readonly IDonationDialogService _dialogService;

        /// <summary>
        /// Stores the application settings associated with this instance.
        /// </summary>
        private readonly HardwareMonitorSettings _settings;

        /// <summary>
        /// Stores the application settings store associated with this instance.
        /// </summary>
        private readonly IHardwareMonitorSettingsStore _settingsStore;

        /// <summary>
        /// Stores the exception log writer associated with this instance.
        /// </summary>
        private readonly HardwareMonitorExceptionLogWriter _logWriter;

        #endregion

        #region Public

        /// <summary>
        /// Shows the donation reminder when it is due.
        /// </summary>
        /// <returns>A task that represents the asynchronous operation.</returns>
        public async Task ShowIfDueAsync()
        {
            try
            {
                var scheduleWasUninitialized = !_settings.DonationReminderNextDisplayUtc.HasValue;
                var utcNow                   = DateTimeOffset.UtcNow;

                if (!DonationReminderSchedule.IsDue(_settings, utcNow))
                {
                    if (scheduleWasUninitialized)
                    {
                        _settingsStore.Save(_settings);
                    }

                    return;
                }

                DonationReminderSchedule.MarkDisplayed(_settings, utcNow);
                _settingsStore.Save(_settings);

                await _dialogService.ShowDonationAsync();
            }
            catch (Exception exception)
            {
                // A non-essential reminder must never prevent MOSAIC from starting or continuing to run.
                _logWriter.WriteException(
                    "AvaloniaDonationReminderService.ShowIfDueAsync",
                    exception);
            }
        }

        #endregion
    }
}
