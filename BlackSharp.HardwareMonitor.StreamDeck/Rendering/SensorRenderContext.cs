// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Actions;
using BlackSharp.HardwareMonitor.StreamDeck.Telemetry;

namespace BlackSharp.HardwareMonitor.StreamDeck.Rendering
{
    /// <summary>
    /// Supplies all state required to render a sensor action surface.
    /// </summary>
    internal sealed class SensorRenderContext
    {
        #region Properties

        /// <summary>
        /// Gets the action settings.
        /// </summary>
        internal SensorActionSettings Settings { get; init; } = new();

        /// <summary>
        /// Gets the selected sensor descriptor, or <see langword="null"/>.
        /// </summary>
        internal SensorDescriptor Sensor { get; init; }

        /// <summary>
        /// Gets the semantic visual status.
        /// </summary>
        internal SensorVisualStatus Status { get; init; }

        /// <summary>
        /// Gets the localized status label for an unavailable live value.
        /// </summary>
        internal string StatusText { get; init; } = string.Empty;

        /// <summary>
        /// Gets the retained historical values.
        /// </summary>
        internal IReadOnlyList<double> History { get; init; } = Array.Empty<double>();

        #endregion
    }
}
