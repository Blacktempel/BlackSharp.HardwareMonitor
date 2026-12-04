// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.StreamDeck.Telemetry
{
    /// <summary>
    /// Flattens hierarchical hardware snapshots into selectable sensor descriptors.
    /// </summary>
    internal static class SensorCatalog
    {
        #region Internal

        /// <summary>
        /// Enumerates all sensors in a hardware snapshot.
        /// </summary>
        /// <param name="snapshot">The hardware snapshot.</param>
        /// <returns>A stable, name-sorted sensor list.</returns>
        internal static IReadOnlyList<SensorDescriptor> Create(HardwareMonitorSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return Array.Empty<SensorDescriptor>();
            }

            var result = new List<SensorDescriptor>();

            foreach (var hardware in snapshot.Hardware)
            {
                AddHardware(result, hardware, string.Empty);
            }

            return result
                .OrderBy(sensor => sensor.HardwareName, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy (sensor => sensor.SensorName  , StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
        }

        /// <summary>
        /// Finds a selected sensor in a hardware snapshot.
        /// </summary>
        /// <param name="snapshot">The hardware snapshot.</param>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <returns>The matching descriptor, or <see langword="null"/>.</returns>
        internal static SensorDescriptor Find(HardwareMonitorSnapshot snapshot, string hardwareID, string sensorID)
        {
            return Create(snapshot).FirstOrDefault(sensor =>
                string.Equals(sensor.HardwareID, hardwareID, StringComparison.Ordinal)
             && string.Equals(sensor.SensorID  , sensorID  , StringComparison.Ordinal));
        }

        #endregion

        #region Private

        /// <summary>
        /// Adds sensors from one hardware node and its descendants.
        /// </summary>
        /// <param name="result">The destination list.</param>
        /// <param name="hardware">The hardware node.</param>
        /// <param name="parentName">The parent display path.</param>
        private static void AddHardware(List<SensorDescriptor> result, HardwareModel hardware, string parentName)
        {
            var hardwareName = string.IsNullOrWhiteSpace(parentName)
                ? hardware.Name
                : $"{parentName} / {hardware.Name}";

            result.AddRange(hardware.Sensors.Select(sensor => new SensorDescriptor
            {
                HardwareID   = hardware.HardwareID,
                HardwareName = hardwareName,
                SensorID     = sensor.SensorID,
                SensorName   = sensor.Name,
                SensorKind   = sensor.SensorKind,
                Value        = sensor.Value,
                Unit         = sensor.Unit,
                TimestampUtc = sensor.TimestampUtc,
            }));

            foreach (var child in hardware.SubHardware)
            {
                AddHardware(result, child, hardwareName);
            }
        }

        #endregion
    }
}
