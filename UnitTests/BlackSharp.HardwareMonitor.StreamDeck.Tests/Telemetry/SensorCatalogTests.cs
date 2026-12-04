// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Telemetry;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Telemetry
{
    /// <summary>
    /// Verifies hierarchical sensor discovery.
    /// </summary>
    [TestClass]
    public sealed class SensorCatalogTests
    {
        #region Public

        /// <summary>
        /// Verifies that sensors on nested hardware retain their complete display path.
        /// </summary>
        [TestMethod]
        public void Create_NestedHardware_ReturnsFlattenedSensor()
        {
            // Arrange
            var snapshot = new HardwareMonitorSnapshot
            {
                Hardware =
                [
                    new HardwareModel
                    {
                        HardwareID = "root",
                        Name       = "CPU",
                        SubHardware =
                        [
                            new HardwareModel
                            {
                                HardwareID = "core",
                                Name       = "Core 0",
                                Sensors =
                                [
                                    new SensorModel
                                    {
                                        SensorID   = "temp",
                                        Name       = "Temperature",
                                        SensorKind = SensorKind.Temperature,
                                        Value      = 65.5,
                                        Unit       = "°C",
                                    },
                                ],
                            },
                        ],
                    },
                ],
            };

            // Act
            var result = SensorCatalog.Create(snapshot);

            // Assert
            Assert.HasCount(1, result);

            Assert.AreEqual("CPU / Core 0", result[0].HardwareName);
            Assert.AreEqual("temp"        , result[0].SensorID    );
            Assert.AreEqual(65.5          , result[0].Value       );
        }

        #endregion
    }
}
