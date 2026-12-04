// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.UI.Services;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies persistence and failure handling for the optional donation reminder.
    /// </summary>
    [TestClass]
    public sealed class AvaloniaDonationReminderServiceTests
    {
        #region Public

        /// <summary>
        /// Checks that initializing the reminder schedule stores the next due date without displaying the dialog.
        /// </summary>
        [TestMethod]
        public async Task FirstStartupPersistsTheScheduleWithoutOpeningADialog()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("mosaic-reminder-");
            var store     = new HardwareMonitorSettingsFileStore(Path.Combine(directory.FullName, "settings.json"));
            var settings  = new HardwareMonitorSettings();
            var dialog    = new RecordedDonationDialog(store);
            var service   = new AvaloniaDonationReminderService(settings, store, new HardwareMonitorExceptionLogWriter(directory.FullName), dialog);

            try
            {
                // Act
                await service.ShowIfDueAsync();
                var firstSchedule = store.TryLoad().DonationReminderNextDisplayUtc;
                await service.ShowIfDueAsync();

                // Assert
                Assert.IsNotNull(firstSchedule);
                Assert.IsNull(settings.DonationReminderLastShownUtc);
                Assert.AreEqual(firstSchedule, store.TryLoad().DonationReminderNextDisplayUtc);
                Assert.AreEqual(0, dialog.OpenCount);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Checks that the due reminder schedule is stored before displaying its dialog.
        /// A display failure is logged and does not prompt another reminder.
        /// </summary>
        /// <param name="displayFails">Whether the dialog presenter throws.</param>
        [DataRow(false)]
        [DataRow(true)]
        [TestMethod]
        public async Task DueReminderIsNotRepeatedEvenWhenTheDialogFails(bool displayFails)
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("mosaic-reminder-");
            var store     = new HardwareMonitorSettingsFileStore(Path.Combine(directory.FullName, "settings.json"));
            var settings  = new HardwareMonitorSettings { DonationReminderNextDisplayUtc = DateTimeOffset.UnixEpoch };
            var dialog    = new RecordedDonationDialog(store) { DisplayFails = displayFails };
            var logPath   = Path.Combine(directory.FullName, "logs");
            var service   = new AvaloniaDonationReminderService(settings, store, new HardwareMonitorExceptionLogWriter(logPath), dialog);

            try
            {
                // Act
                await service.ShowIfDueAsync();
                await service.ShowIfDueAsync();

                // Assert
                Assert.AreEqual(1, dialog.OpenCount);
                Assert.IsNotNull(dialog.SavedSchedule);
                var saved = dialog.SavedSchedule;

                Assert.IsNotNull(saved.DonationReminderLastShownUtc);
                Assert.AreEqual(saved.DonationReminderLastShownUtc.Value.Add(DonationReminderSchedule.ReminderInterval), saved.DonationReminderNextDisplayUtc);

                if (displayFails)
                {
                    var entry = File.ReadAllText(Directory.GetFiles(logPath).Single());
                    StringAssert.Contains(entry, "AvaloniaDonationReminderService.ShowIfDueAsync");
                    StringAssert.Contains(entry, "Fixture dialog unavailable.");
                }
                else
                {
                    Assert.IsFalse(Directory.Exists(logPath));
                }
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Records the schedule found on disk when presentation is requested.
        /// </summary>
        private sealed class RecordedDonationDialog(HardwareMonitorSettingsFileStore store) : IDonationDialogService
        {
            #region Properties

            /// <summary>
            /// Gets or sets whether presenting the dialog fails.
            /// </summary>
            internal bool DisplayFails { get; init; }

            /// <summary>
            /// Gets the number of times presentation was requested.
            /// </summary>
            internal int OpenCount { get; private set; }

            /// <summary>
            /// Gets the saved settings observed during presentation.
            /// </summary>
            internal HardwareMonitorSettings SavedSchedule { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public Task ShowDonationAsync()
            {
                ++OpenCount;
                SavedSchedule = store.TryLoad();

                return DisplayFails
                    ? Task.FromException(new InvalidOperationException("Fixture dialog unavailable."))
                    : Task.CompletedTask;
            }

            #endregion
        }

        #endregion
    }
}
