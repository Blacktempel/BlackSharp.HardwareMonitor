// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Connections;
using BlackSharp.HardwareMonitor.StreamDeck.Localization;
using BlackSharp.HardwareMonitor.StreamDeck.Rendering;
using BlackSharp.HardwareMonitor.StreamDeck.Telemetry;

namespace BlackSharp.HardwareMonitor.StreamDeck.Actions
{
    /// <summary>
    /// Tracks configuration and graph history for one visible Stream Deck sensor action.
    /// </summary>
    internal sealed class SensorActionInstance
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="SensorActionInstance"/> class.
        /// </summary>
        /// <param name="contextID">The Stream Deck action context identifier.</param>
        /// <param name="deviceID">The Stream Deck device identifier.</param>
        /// <param name="target">The action surface type.</param>
        /// <param name="settings">The initial action settings.</param>
        internal SensorActionInstance(
            string contextID,
            string deviceID,
            SensorRenderTarget target,
            SensorActionSettings settings)
        {
            ContextID = contextID;
            DeviceID  = deviceID;
            Target    = target;
            Settings  = settings;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Retains timestamped graph samples for this action instance.
        /// </summary>
        readonly SensorHistory _history = new();

        /// <summary>
        /// Stores the last data URL to suppress redundant Stream Deck updates.
        /// </summary>
        string _lastImage = string.Empty;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the Stream Deck action context identifier.
        /// </summary>
        internal string ContextID { get; }

        /// <summary>
        /// Gets the Stream Deck device identifier.
        /// </summary>
        internal string DeviceID { get; }

        /// <summary>
        /// Gets the action surface type.
        /// </summary>
        internal SensorRenderTarget Target { get; }

        /// <summary>
        /// Gets or sets the current action settings.
        /// </summary>
        internal SensorActionSettings Settings { get; set; }

        #endregion

        #region Internal

        /// <summary>
        /// Builds the current rendered image from shared connection data.
        /// </summary>
        /// <param name="connection">The current connection snapshot.</param>
        /// <param name="strings">Localized action-state labels.</param>
        /// <returns>A data URL when the image changed; otherwise, <see langword="null"/>.</returns>
        internal string Render(ConnectionSnapshot connection, PluginStrings strings)
        {
            var sensor = SensorCatalog.Find(connection?.Hardware, Settings.HardwareID, Settings.SensorID);
            var status = GetStatus(connection, sensor);

            if (sensor?.Value is { } value)
            {
                _history.Add(
                    connection?.TimestampUtc ?? sensor.TimestampUtc,
                    value,
                    TimeSpan.FromSeconds(Settings.HistorySeconds));
                status = SensorSvgRenderer.GetThresholdStatus(value, Settings);
            }

            if (status != SensorVisualStatus.Critical
             && connection?.IsSensorWarningActive(Settings.HardwareID, Settings.SensorID) == true)
            {
                status = SensorVisualStatus.Warning;
            }

            var statusText = status switch
            {
                SensorVisualStatus.Connecting => strings.Connecting,
                SensorVisualStatus.Offline    => strings.Offline,
                _                             => strings.NoData,
            };

            var image = SensorSvgRenderer.RenderDataUrl(new SensorRenderContext
            {
                Settings   = Settings,
                Sensor     = sensor,
                Status     = status,
                StatusText = statusText,
                History    = _history.GetValues(),
            }, Target);

            if (string.Equals(image, _lastImage, StringComparison.Ordinal))
            {
                return null;
            }

            _lastImage = image;

            return image;
        }

        #endregion

        #region Private

        /// <summary>
        /// Maps service and selection state to a visual status.
        /// </summary>
        /// <param name="connection">The current connection snapshot.</param>
        /// <param name="sensor">The selected sensor descriptor.</param>
        /// <returns>The corresponding visual status.</returns>
        private static SensorVisualStatus GetStatus(ConnectionSnapshot connection, SensorDescriptor sensor)
        {
            if (connection == null || connection.State is ConnectionState.Disconnected or ConnectionState.Error)
            {
                return SensorVisualStatus.Offline;
            }

            if (connection.State == ConnectionState.Connecting)
            {
                return SensorVisualStatus.Connecting;
            }

            return sensor?.Value.HasValue == true
                ? SensorVisualStatus.Normal
                : SensorVisualStatus.NoData;
        }

        #endregion
    }
}
