// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.StreamDeck
{
    /// <summary>
    /// Defines stable identifiers and defaults shared by the Stream Deck plugin components.
    /// </summary>
    internal static class StreamDeckPluginConstants
    {
        #region Fields

        /// <summary>
        /// Defines the stable plugin identifier registered with Stream Deck.
        /// </summary>
        internal const string PluginUUID = "com.blacksharp.hardwaremonitor";

        /// <summary>
        /// Defines the stable reusable sensor action identifier.
        /// </summary>
        internal const string SensorActionUUID = PluginUUID + ".sensor";

        /// <summary>
        /// Defines the stable identifier of the automatically configured local profile.
        /// </summary>
        internal const string LocalProfileID = "local";

        /// <summary>
        /// Defines the persisted name of the built-in local profile.
        /// </summary>
        internal const string LocalProfileName = "Local";

        /// <summary>
        /// Defines the current persisted plugin configuration format version.
        /// </summary>
        internal const int ConfigurationVersion = 1;

        /// <summary>
        /// Defines the default action refresh interval in milliseconds.
        /// </summary>
        internal const int DefaultActionUpdateIntervalMilliseconds = 1000;

        /// <summary>
        /// Defines the minimum accepted action refresh interval in milliseconds.
        /// </summary>
        internal const int MinimumActionUpdateIntervalMilliseconds = 250;

        /// <summary>
        /// Defines the maximum accepted action refresh interval in milliseconds.
        /// </summary>
        internal const int MaximumActionUpdateIntervalMilliseconds = 60000;

        /// <summary>
        /// Defines the maximum retained graph sample count for one action.
        /// </summary>
        internal const int MaximumHistorySamples = 120;

        /// <summary>
        /// Defines the requested interval between sensor updates from the service.
        /// </summary>
        internal static readonly TimeSpan ServiceUpdateInterval = TimeSpan.FromSeconds(1);

        /// <summary>
        /// Defines how often an established service client is checked for a newer snapshot.
        /// </summary>
        internal static readonly TimeSpan ConnectionPollInterval = TimeSpan.FromMilliseconds(500);

        /// <summary>
        /// Defines how often service warning rule definitions are reloaded.
        /// </summary>
        internal static readonly TimeSpan SensorWarningRuleRefreshInterval = TimeSpan.FromSeconds(30);

        #endregion
    }
}
