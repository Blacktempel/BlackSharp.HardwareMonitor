// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.StreamDeck.Localization
{
    /// <summary>
    /// Contains localized short labels rendered by sensor actions.
    /// </summary>
    internal sealed class PluginStrings
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="PluginStrings"/> class.
        /// </summary>
        /// <param name="connecting">The text shown while establishing a service connection.</param>
        /// <param name="offline">The text shown when the service is unavailable.</param>
        /// <param name="noData">The text shown when no sensor is selected or available.</param>
        internal PluginStrings(string connecting, string offline, string noData)
        {
            Connecting = connecting ?? throw new ArgumentNullException(nameof(connecting));
            Offline    = offline    ?? throw new ArgumentNullException(nameof(offline   ));
            NoData     = noData     ?? throw new ArgumentNullException(nameof(noData    ));
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the text shown while establishing a service connection.
        /// </summary>
        internal string Connecting { get; }

        /// <summary>
        /// Gets the text shown when the service is unavailable.
        /// </summary>
        internal string Offline { get; }

        /// <summary>
        /// Gets the localized placeholder text for an empty sensor selection.
        /// </summary>
        internal string NoData { get; }

        #endregion
    }
}
