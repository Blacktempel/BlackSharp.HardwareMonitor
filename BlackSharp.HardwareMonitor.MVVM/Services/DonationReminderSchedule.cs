// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Provides the display schedule used by the optional donation reminder.
    /// </summary>
    public static class DonationReminderSchedule
    {
        #region Fields

        /// <summary>
        /// Defines how long a new installation remains free from donation reminders.
        /// </summary>
        public static readonly TimeSpan InitialDelay     = TimeSpan.FromDays(14);

        /// <summary>
        /// Defines the minimum interval between donation reminders.
        /// </summary>
        public static readonly TimeSpan ReminderInterval = TimeSpan.FromDays(90);

        #endregion

        #region Public

        /// <summary>
        /// Determines whether the donation reminder is due and initializes its schedule when necessary.
        /// </summary>
        /// <param name="settings">The application settings that hold the reminder state.</param>
        /// <param name="utcNow">The current UTC time.</param>
        /// <returns>
        /// <see langword="true"/> when the reminder is due; otherwise, <see langword="false"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="settings"/> is <see langword="null"/>.</exception>
        public static bool IsDue(HardwareMonitorSettings settings, DateTimeOffset utcNow)
        {
            ArgumentNullException.ThrowIfNull(settings);

            if (!settings.DonationReminderNextDisplayUtc.HasValue)
            {
                settings.DonationReminderNextDisplayUtc = utcNow.Add(InitialDelay);

                return false;
            }

            var nextDisplayUtc = settings.DonationReminderNextDisplayUtc.Value;

            // A reminder may be postponed only within the supported interval. Treat timestamps farther in the future as
            // tampered state and show the reminder now; MarkDisplayed then restores the regular schedule.
            return nextDisplayUtc > utcNow.Add(ReminderInterval)
                || utcNow >= nextDisplayUtc;
        }

        /// <summary>
        /// Records that the donation reminder was displayed and schedules the next reminder.
        /// </summary>
        /// <param name="settings">The application settings that hold the reminder state.</param>
        /// <param name="utcNow">The current UTC time.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="settings"/> is <see langword="null"/>.</exception>
        public static void MarkDisplayed(HardwareMonitorSettings settings, DateTimeOffset utcNow)
        {
            ArgumentNullException.ThrowIfNull(settings);

            settings.DonationReminderLastShownUtc   = utcNow;
            settings.DonationReminderNextDisplayUtc = utcNow.Add(ReminderInterval);
        }

        #endregion
    }
}
