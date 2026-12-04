// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.StreamDeck.Connections
{
    /// <summary>
    /// Defines the observable lifecycle states of a service connection.
    /// </summary>
    internal enum ConnectionState
    {
        /// <summary>
        /// Indicates an idle connection state.
        /// </summary>
        Disconnected,

        /// <summary>
        /// Indicates that the plugin is establishing a service connection.
        /// </summary>
        Connecting,

        /// <summary>
        /// Indicates that live hardware data is available.
        /// </summary>
        Connected,

        /// <summary>
        /// Indicates that the latest connection attempt failed.
        /// </summary>
        Error,
    }
}
