// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.StreamDeck.Actions
{
    /// <summary>
    /// Stores the complete per-action sensor selection and appearance configuration.
    /// </summary>
    internal sealed class SensorActionSettings
    {
        #region Properties

        /// <summary>
        /// Gets or sets the selected connection profile identifier.
        /// </summary>
        public string ProfileID { get; set; } = StreamDeckPluginConstants.LocalProfileID;

        /// <summary>
        /// Gets or sets the selected hardware identifier.
        /// </summary>
        public string HardwareID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the last known display name of the selected hardware for offline inspector rendering.
        /// </summary>
        public string HardwareName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the selected sensor identifier.
        /// </summary>
        public string SensorID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the last known display name of the selected sensor for offline inspector rendering.
        /// </summary>
        public string SensorName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the visual composition.
        /// </summary>
        public SensorViewMode ViewMode { get; set; } = SensorViewMode.ValueAndGraph;

        /// <summary>
        /// Gets or sets a value indicating whether the hardware name is displayed.
        /// </summary>
        public bool ShowHardwareName { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the sensor name is displayed.
        /// </summary>
        public bool ShowSensorName { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the sensor unit is displayed.
        /// </summary>
        public bool ShowUnit { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether a sensor-kind icon is displayed.
        /// </summary>
        public bool ShowIcon { get; set; } = false;

        /// <summary>
        /// Gets or sets the number of decimal places, or -1 for automatic formatting.
        /// </summary>
        public int DecimalPlaces { get; set; } = -1;

        /// <summary>
        /// Gets or sets the normal foreground color in CSS hexadecimal notation.
        /// </summary>
        public string ForegroundColor { get; set; } = "#F4F7FB";

        /// <summary>
        /// Gets or sets the normal graph color in CSS hexadecimal notation.
        /// </summary>
        public string AccentColor { get; set; } = "#44D7FF";

        /// <summary>
        /// Gets or sets the surface background color in CSS hexadecimal notation.
        /// </summary>
        public string BackgroundColor { get; set; } = "#070A10";

        /// <summary>
        /// Gets or sets the warning color in CSS hexadecimal notation.
        /// </summary>
        public string WarningColor { get; set; } = "#FFB020";

        /// <summary>
        /// Gets or sets the critical color in CSS hexadecimal notation.
        /// </summary>
        public string CriticalColor { get; set; } = "#FF496C";

        /// <summary>
        /// Gets or sets the optional graph minimum.
        /// </summary>
        public double? GraphMinimum { get; set; }

        /// <summary>
        /// Gets or sets the optional graph maximum.
        /// </summary>
        public double? GraphMaximum { get; set; }

        /// <summary>
        /// Gets or sets the optional warning threshold.
        /// </summary>
        public double? WarningThreshold { get; set; }

        /// <summary>
        /// Gets or sets the optional critical threshold.
        /// </summary>
        public double? CriticalThreshold { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether threshold comparisons are inverted.
        /// </summary>
        public bool InvertThresholds { get; set; }

        /// <summary>
        /// Gets or sets the graph history duration in seconds.
        /// </summary>
        public int HistorySeconds { get; set; } = 60;

        #endregion

        #region Internal

        /// <summary>
        /// Normalizes settings received from the property inspector.
        /// </summary>
        internal void Normalize()
        {
            ProfileID       = string.IsNullOrWhiteSpace(ProfileID) ? StreamDeckPluginConstants.LocalProfileID : ProfileID.Trim();

            HardwareID      = HardwareID  ?.Trim() ?? string.Empty;
            HardwareName    = HardwareName?.Trim() ?? string.Empty;
            SensorID        = SensorID    ?.Trim() ?? string.Empty;
            SensorName      = SensorName  ?.Trim() ?? string.Empty;

            DecimalPlaces   = Math.Clamp(DecimalPlaces , -1,   6);
            HistorySeconds  = Math.Clamp(HistorySeconds, 10, 600);

            ForegroundColor = NormalizeColor(ForegroundColor, "#F4F7FB");
            AccentColor     = NormalizeColor(AccentColor    , "#44D7FF");
            BackgroundColor = NormalizeColor(BackgroundColor, "#070A10");
            WarningColor    = NormalizeColor(WarningColor   , "#FFB020");
            CriticalColor   = NormalizeColor(CriticalColor  , "#FF496C");
        }

        #endregion

        #region Private

        /// <summary>
        /// Validates a six-digit CSS hexadecimal color.
        /// </summary>
        /// <param name="value">The candidate color.</param>
        /// <param name="fallback">The fallback color.</param>
        /// <returns>The normalized color.</returns>
        private static string NormalizeColor(string value, string fallback)
        {
            if (value?.Length == 7
             && value[0] == '#'
             && value.Skip(1).All(Uri.IsHexDigit))
            {
                return value.ToUpperInvariant();
            }

            return fallback;
        }

        #endregion
    }
}
