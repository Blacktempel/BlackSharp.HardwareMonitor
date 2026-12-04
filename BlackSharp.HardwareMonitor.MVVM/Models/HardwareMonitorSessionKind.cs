// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Defines whether a hardware monitor session represents a live connection or imported data.
    /// </summary>
    public enum HardwareMonitorSessionKind
    {
        /// <summary>
        /// Identifies a live service connection.
        /// </summary>
        Live     = 0,

        /// <summary>
        /// Identifies an immutable hardware data import.
        /// </summary>
        Imported = 1,
    }
}
