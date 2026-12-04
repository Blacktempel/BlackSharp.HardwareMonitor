// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Globalization.Germany;
using BlackSharp.HardwareMonitor.MVVM.Enums;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Resolves optional client decorations for the user's local calendar date.
    /// </summary>
    public static class SpecialEffectSchedule
    {
        #region Public

        /// <summary>
        /// Gets the seasonal decorations that can be selected in client settings.
        /// </summary>
        public static IReadOnlyList<SpecialEffectKind> Available { get; } =
        [
            SpecialEffectKind.ValentinesDay,
            SpecialEffectKind.Easter,
            SpecialEffectKind.Halloween,
            SpecialEffectKind.Christmas,
            SpecialEffectKind.NewYearsEve,
            SpecialEffectKind.NewYear,
        ];

        /// <summary>
        /// Resolves the decoration to display for a local date and client preference.
        /// </summary>
        /// <param name="date">The user's local date.</param>
        /// <param name="settings">The client's decoration settings.</param>
        /// <returns>The manually selected or scheduled decoration; <see cref="SpecialEffectKind.Automatic"/> for the standard interface.</returns>
        public static SpecialEffectKind Resolve(DateTime date, HardwareMonitorSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);

            if (!settings.SpecialEffectsEnabled)
            {
                return SpecialEffectKind.Automatic;
            }

            if (settings.ForcedSpecialEffect != SpecialEffectKind.Automatic)
            {
                return Available.Contains(settings.ForcedSpecialEffect)
                     ? settings.ForcedSpecialEffect
                     : SpecialEffectKind.Automatic;
            }

            // Determine the decoration for the current date.
            foreach (var kind in Available)
            {
                if (settings.EnabledSpecialEffects?.Contains(kind) == true && IsWithinWindow(kind, date.Date))
                {
                    return kind;
                }
            }

            return SpecialEffectKind.Automatic;
        }

        /// <summary>
        /// Checks whether a date lies in a decoration's seasonal display window.
        /// </summary>
        /// <param name="kind">The decoration to check.</param>
        /// <param name="date">The user's local date.</param>
        /// <returns>Whether the decoration is scheduled for that date.</returns>
        public static bool IsWithinWindow(SpecialEffectKind kind, DateTime date)
        {
            date = date.Date;

            return kind switch
            {
                SpecialEffectKind.ValentinesDay => date.Month == 2  && date.Day == 14,

                SpecialEffectKind.Easter        => date >= GermanHolidays.CalculateEasterSunday(date.Year).AddDays(-7)
                                                && date <= GermanHolidays.CalculateEasterMonday(date.Year),

                SpecialEffectKind.Halloween     => (date.Month == 10 && date.Day >= 24)
                                                || (date.Month == 11 && date.Day <= 1),

                SpecialEffectKind.Christmas     => date >= AdventCalendar.GetFirstAdventSunday(date.Year)
                                                && date <= new DateTime(date.Year, 12, 26),

                SpecialEffectKind.NewYearsEve   => date.Month == 12 && date.Day >= 30,

                SpecialEffectKind.NewYear       => date.Month == 1  && date.Day <= 3,
                _                               => false,
            };
        }

        #endregion
    }
}
