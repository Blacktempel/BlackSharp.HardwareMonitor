// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Calculates Advent Sundays and the number of candles lit on a local date.
    /// </summary>
    public static class AdventCalendar
    {
        #region Public

        /// <summary>
        /// Gets the first Advent Sunday in the supplied calendar year.
        /// </summary>
        /// <param name="year">The calendar year.</param>
        /// <returns>The first Sunday of Advent at midnight.</returns>
        public static DateTime GetFirstAdventSunday(int year)
        {
            var christmasEve = new DateTime(year, 12, 24);
            var fourthSunday = christmasEve.AddDays(-(int)christmasEve.DayOfWeek);

            return fourthSunday.AddDays(-21);
        }

        /// <summary>
        /// Gets how many of the four Advent candles are lit on the supplied local date.
        /// </summary>
        /// <param name="date">The local date to evaluate.</param>
        /// <returns>A value from zero to four.</returns>
        public static int GetLitCandleCount(DateTime date)
        {
            var firstSunday = GetFirstAdventSunday(date.Year);

            if (date.Date < firstSunday || date.Month != 12 && date.Month != 11)
            {
                return 0;
            }

            return Math.Clamp((int)((date.Date - firstSunday).TotalDays / 7) + 1, 0, 4);
        }

        #endregion
    }
}
