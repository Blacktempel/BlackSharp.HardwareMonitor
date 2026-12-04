// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Services
{
    /// <summary>
    /// Verifies the behavior of the donation reminder schedule.
    /// </summary>
    [TestClass]
    public sealed class DonationReminderScheduleTests
    {
        #region Public

        /// <summary>
        /// Verifies the reminder grace period for a new installation.
        /// </summary>
        [TestMethod]
        public void IsDue_FirstEvaluationSchedulesInitialDelay()
        {
            // Arrange
            var settings = new HardwareMonitorSettings();
            var utcNow   = new DateTimeOffset(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);

            // Act
            var isDue = DonationReminderSchedule.IsDue(settings, utcNow);

            // Assert
            Assert.IsFalse(isDue);
            Assert.IsNull(settings.DonationReminderLastShownUtc);
            Assert.AreEqual(
                utcNow.Add(DonationReminderSchedule.InitialDelay),
                settings.DonationReminderNextDisplayUtc);
        }

        /// <summary>
        /// Verifies that the reminder becomes due only at its scheduled time.
        /// </summary>
        [TestMethod]
        public void IsDue_UsesScheduledDisplayTime()
        {
            // Arrange
            var displayTime = new DateTimeOffset(2026, 10, 3, 12, 0, 0, TimeSpan.Zero);
            var settings = new HardwareMonitorSettings
            {
                DonationReminderNextDisplayUtc = displayTime,
            };

            // Act and assert
            Assert.IsFalse(DonationReminderSchedule.IsDue(settings, displayTime.AddTicks(-1)));
            Assert.IsTrue (DonationReminderSchedule.IsDue(settings, displayTime             ));
            Assert.IsTrue (DonationReminderSchedule.IsDue(settings, displayTime.AddDays(1)  ));
        }

        /// <summary>
        /// Verifies that displaying the reminder records its timestamp and starts a new interval.
        /// </summary>
        [TestMethod]
        public void MarkDisplayed_RecordsTimestampAndSchedulesNextReminder()
        {
            // Arrange
            var settings = new HardwareMonitorSettings();
            var utcNow   = new DateTimeOffset(2026, 10, 3, 12, 0, 0, TimeSpan.Zero);

            // Act
            DonationReminderSchedule.MarkDisplayed(settings, utcNow);

            // Assert
            Assert.AreEqual(utcNow, settings.DonationReminderLastShownUtc);
            Assert.AreEqual(
                utcNow.Add(DonationReminderSchedule.ReminderInterval),
                settings.DonationReminderNextDisplayUtc);
        }

        /// <summary>
        /// Verifies reminder scheduling for timestamps beyond the supported interval.
        /// </summary>
        [TestMethod]
        public void IsDue_DisplayTimeBeyondMaximumIntervalIsDueImmediately()
        {
            // Arrange
            var utcNow = new DateTimeOffset(2026, 10, 3, 12, 0, 0, TimeSpan.Zero);
            var settings = new HardwareMonitorSettings
            {
                DonationReminderNextDisplayUtc = utcNow.Add(DonationReminderSchedule.ReminderInterval),
            };

            // Act and assert
            Assert.IsFalse(DonationReminderSchedule.IsDue(settings, utcNow));

            settings.DonationReminderNextDisplayUtc = settings.DonationReminderNextDisplayUtc.Value.AddTicks(1);

            Assert.IsTrue(DonationReminderSchedule.IsDue(settings, utcNow));
        }

        #endregion
    }
}
