// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Enums
{
    /// <summary>
    /// Defines the time spans offered for recorded sensor history.
    /// </summary>
    public enum SensorHistoryRange
    {
        /// <summary>
        /// Represents the most recent hour.
        /// </summary>
        OneHour,

        /// <summary>
        /// Represents the most recent day.
        /// </summary>
        OneDay,

        /// <summary>
        /// Represents the most recent week.
        /// </summary>
        OneWeek,

        /// <summary>
        /// Represents the most recent month.
        /// </summary>
        OneMonth,
    }
}
