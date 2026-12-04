// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.StreamDeck.Actions
{
    /// <summary>
    /// Defines the visual composition used for a sensor action.
    /// </summary>
    internal enum SensorViewMode
    {
        /// <summary>
        /// Shows the sensor value with a compact historical sparkline.
        /// </summary>
        ValueAndGraph,

        /// <summary>
        /// Shows the current sensor value.
        /// </summary>
        ValueOnly,

        /// <summary>
        /// Gives the historical graph most of the available surface.
        /// </summary>
        GraphFocused,
    }
}
