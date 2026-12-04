// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.StreamDeck.Telemetry
{
    /// <summary>
    /// Describes a selectable sensor and the hardware path that owns it.
    /// </summary>
    internal sealed class SensorDescriptor
    {
        #region Properties

        /// <summary>
        /// Gets the hardware identifier.
        /// </summary>
        internal string HardwareID { get; init; } = string.Empty;

        /// <summary>
        /// Gets the hardware display path.
        /// </summary>
        internal string HardwareName { get; init; } = string.Empty;

        /// <summary>
        /// Gets the sensor identifier.
        /// </summary>
        internal string SensorID { get; init; } = string.Empty;

        /// <summary>
        /// Gets the sensor display name.
        /// </summary>
        internal string SensorName { get; init; } = string.Empty;

        /// <summary>
        /// Gets the sensor kind.
        /// </summary>
        internal SensorKind SensorKind { get; init; }

        /// <summary>
        /// Gets the current value.
        /// </summary>
        internal double? Value { get; init; }

        /// <summary>
        /// Gets the reported value unit.
        /// </summary>
        internal string Unit { get; init; } = string.Empty;

        /// <summary>
        /// Gets the sensor timestamp in UTC.
        /// </summary>
        internal DateTime TimestampUtc { get; init; }

        #endregion
    }
}
