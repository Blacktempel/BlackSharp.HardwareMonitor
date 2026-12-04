// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.StreamDeck.Connections
{
    /// <summary>
    /// Stores global plugin preferences and service connection profiles.
    /// </summary>
    internal sealed class PluginConfiguration
    {
        #region Properties

        /// <summary>
        /// Gets or sets the persisted configuration schema version.
        /// </summary>
        public int Version { get; set; } = StreamDeckPluginConstants.ConfigurationVersion;

        /// <summary>
        /// Gets or sets the preferred culture name, or <c>auto</c> for automatic selection.
        /// </summary>
        public string Language { get; set; } = "auto";

        /// <summary>
        /// Gets or sets the configured connection profiles.
        /// </summary>
        public List<ConnectionProfile> Profiles { get; set; } = new();

        #endregion
    }
}
