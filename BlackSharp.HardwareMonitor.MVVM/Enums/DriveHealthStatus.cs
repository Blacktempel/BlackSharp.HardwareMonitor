// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Enums
{
    /// <summary>
    /// Identifies the SMART health indicator for a drive.
    /// </summary>
    internal enum DriveHealthStatus
    {
        /// <summary>
        /// The node has no drive health indicator.
        /// </summary>
        None,

        /// <summary>
        /// The drive does not report a SMART health assessment.
        /// </summary>
        Unavailable,

        /// <summary>
        /// SMART reports good health.
        /// </summary>
        Good,

        /// <summary>
        /// SMART reports a condition to monitor.
        /// </summary>
        Caution,

        /// <summary>
        /// SMART reports a serious condition.
        /// </summary>
        Warning,

        /// <summary>
        /// SMART reports a failed or failing condition.
        /// </summary>
        Bad,
    }
}
