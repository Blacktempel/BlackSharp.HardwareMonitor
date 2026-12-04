// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.StreamDeck.Connections
{
    /// <summary>
    /// Captures the latest data and status published by one shared connection.
    /// </summary>
    internal sealed class ConnectionSnapshot
    {
        #region Properties

        /// <summary>
        /// Gets an empty disconnected snapshot.
        /// </summary>
        internal static ConnectionSnapshot Empty { get; } = new();

        /// <summary>
        /// Gets the current connection state.
        /// </summary>
        internal ConnectionState State { get; init; }

        /// <summary>
        /// Gets the most recently received hardware snapshot.
        /// </summary>
        internal HardwareMonitorSnapshot Hardware { get; init; } = HardwareMonitorSnapshot.Empty;

        /// <summary>
        /// Gets the sensor warning rules read from the service.
        /// </summary>
        internal IReadOnlyList<SensorWarningRule> SensorWarningRules { get; init; } = Array.Empty<SensorWarningRule>();

        /// <summary>
        /// Gets the identifiers of currently active service warning rules.
        /// </summary>
        internal IReadOnlyList<string> ActiveSensorWarningRuleIDs { get; init; } = Array.Empty<string>();

        /// <summary>
        /// Gets a sanitized failure message suitable for display.
        /// </summary>
        internal string ErrorMessage { get; init; } = string.Empty;

        /// <summary>
        /// Gets the UTC time at which this connection snapshot was produced.
        /// </summary>
        internal DateTime TimestampUtc { get; init; } = DateTime.UtcNow;

        #endregion

        #region Internal

        /// <summary>
        /// Checks whether an active service warning rule matches a sensor.
        /// </summary>
        /// <param name="hardwareID">The sensor's hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <returns><see langword="true"/> when an enabled matching rule is active.</returns>
        internal bool IsSensorWarningActive(string hardwareID, string sensorID)
        {
            if (State != ConnectionState.Connected || ActiveSensorWarningRuleIDs.Count == 0)
            {
                return false;
            }

            // Check the service's rules for an active match to both sensor identifiers.
            foreach (var rule in SensorWarningRules)
            {
                if (rule.IsEnabled
                 && string.Equals(rule.HardwareID, hardwareID, StringComparison.OrdinalIgnoreCase)
                 && string.Equals(rule.SensorID  , sensorID  , StringComparison.OrdinalIgnoreCase)
                 && ActiveSensorWarningRuleIDs.Contains(rule.ID, StringComparer.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        #endregion
    }
}
