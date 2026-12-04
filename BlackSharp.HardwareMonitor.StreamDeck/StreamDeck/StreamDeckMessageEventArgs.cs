// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.StreamDeck.StreamDeck
{
    /// <summary>
    /// Supplies one complete JSON message received from Stream Deck.
    /// </summary>
    internal sealed class StreamDeckMessageEventArgs : EventArgs
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="StreamDeckMessageEventArgs"/> class.
        /// </summary>
        /// <param name="json">The complete JSON message.</param>
        internal StreamDeckMessageEventArgs(string json)
        {
            Json = json;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the complete JSON message.
        /// </summary>
        internal string Json { get; }

        #endregion
    }
}
