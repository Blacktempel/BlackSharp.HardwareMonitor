// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.StreamDeck.Rendering
{
    /// <summary>
    /// Defines the semantic status applied to sensor artwork.
    /// </summary>
    internal enum SensorVisualStatus
    {
        /// <summary>
        /// Indicates a normal live value.
        /// </summary>
        Normal,

        /// <summary>
        /// Indicates that the warning threshold is active.
        /// </summary>
        Warning,

        /// <summary>
        /// Indicates that the critical threshold is active.
        /// </summary>
        Critical,

        /// <summary>
        /// Indicates that the service is connecting.
        /// </summary>
        Connecting,

        /// <summary>
        /// Indicates that the selected connection is offline.
        /// </summary>
        Offline,

        /// <summary>
        /// Indicates an empty or unavailable sensor selection.
        /// </summary>
        NoData,
    }
}
