// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Identifies a favorite sensor and stores its display labels.
    /// </summary>
    public sealed class FavoriteSensorReference
    {
        #region Properties

        /// <summary>
        /// Gets or sets the connection profile identifier.
        /// </summary>
        public string ConnectionID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the owning hardware identifier.
        /// </summary>
        public string HardwareID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the sensor identifier within the hardware.
        /// </summary>
        public string SensorID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the last known connection name.
        /// </summary>
        public string ConnectionName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the last known hardware name.
        /// </summary>
        public string HardwareName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the last known hardware category.
        /// </summary>
        public HardwareKind HardwareKind { get; set; }

        /// <summary>
        /// Gets or sets the last known sensor name.
        /// </summary>
        public string SensorName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user-defined sensor label.
        /// </summary>
        public string Alias { get; set; } = string.Empty;

        #endregion
    }
}
