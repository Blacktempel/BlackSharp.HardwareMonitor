// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;

namespace BlackSharp.HardwareMonitor.StreamDeck.Telemetry
{
    /// <summary>
    /// Maintains timestamped sensor values with sample-count and age limits for one action instance.
    /// </summary>
    internal sealed class SensorHistory
    {
        #region Fields

        /// <summary>
        /// Synchronizes updates and copies of the retained sensor samples.
        /// </summary>
        readonly object _synchronizationRoot = new();

        /// <summary>
        /// Stores timestamped samples in arrival order.
        /// </summary>
        readonly SegmentedRingBuffer<SensorHistorySample> _samples = new(128);

        #endregion

        #region Internal

        /// <summary>
        /// Adds a finite value and removes samples outside the configured window.
        /// </summary>
        /// <param name="timestampUtc">The sample timestamp.</param>
        /// <param name="value">The sample value.</param>
        /// <param name="duration">The retained history duration.</param>
        internal void Add(DateTime timestampUtc, double value, TimeSpan duration)
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            lock (_synchronizationRoot)
            {
                if (!_samples.TryGetLast(out var last) || timestampUtc > last.TimestampUtc)
                {
                    _samples.Add(new SensorHistorySample(timestampUtc, value));
                }

                var minimumTime = timestampUtc - duration;

                _samples.TrimWhile(sample => sample.TimestampUtc < minimumTime);
                _samples.TrimToCount(StreamDeckPluginConstants.MaximumHistorySamples);
            }
        }

        /// <summary>
        /// Returns a stable copy of all retained values.
        /// </summary>
        /// <returns>The retained numeric values.</returns>
        internal IReadOnlyList<double> GetValues()
        {
            lock (_synchronizationRoot)
            {
                return _samples.ToArray().Select(sample => sample.Value).ToArray();
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Stores one timestamped sensor value.
        /// </summary>
        /// <param name="TimestampUtc">The UTC sample time.</param>
        /// <param name="Value">The numeric sample value.</param>
        readonly record struct SensorHistorySample(DateTime TimestampUtc, double Value);

        #endregion
    }
}
