// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.StreamDeck.Rendering
{
    /// <summary>
    /// Defines the Stream Deck surface for which sensor artwork is rendered.
    /// </summary>
    internal enum SensorRenderTarget
    {
        /// <summary>
        /// Identifies a square keypad surface.
        /// </summary>
        Key,

        /// <summary>
        /// Identifies a 200 by 100 pixel encoder touch-strip segment.
        /// </summary>
        Encoder,
    }
}
