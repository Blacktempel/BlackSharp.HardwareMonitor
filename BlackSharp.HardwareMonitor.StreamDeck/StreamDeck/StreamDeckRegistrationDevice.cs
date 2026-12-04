// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.StreamDeck.StreamDeck
{
    /// <summary>
    /// Describes one Stream Deck device included in native plugin registration information.
    /// </summary>
    internal sealed class StreamDeckRegistrationDevice
    {
        #region Properties

        /// <summary>
        /// Gets the application-scoped device identifier.
        /// </summary>
        internal string ID { get; init; } = string.Empty;

        /// <summary>
        /// Gets the user-visible device name.
        /// </summary>
        internal string Name { get; init; } = string.Empty;

        /// <summary>
        /// Gets the numeric Elgato device type.
        /// </summary>
        internal int Type { get; init; }

        /// <summary>
        /// Gets the number of keypad columns.
        /// </summary>
        internal int Columns { get; init; }

        /// <summary>
        /// Gets the number of keypad rows.
        /// </summary>
        internal int Rows { get; init; }

        #endregion
    }
}
