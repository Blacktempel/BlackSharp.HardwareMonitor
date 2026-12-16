// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Actions;
using System.Text.Json;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Actions
{
    /// <summary>
    /// Verifies normalization of persisted Stream Deck action settings.
    /// </summary>
    [TestClass]
    public sealed class SensorActionSettingsTests
    {
        #region Public

        /// <summary>
        /// Verifies the hidden icon default and an explicitly saved visible icon.
        /// </summary>
        [TestMethod]
        public void Deserialize_ShowIconDefaultsToFalseAndPreservesTrue()
        {
            // Arrange
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

            // Act
            var defaults = JsonSerializer.Deserialize<SensorActionSettings>("{}", options);
            var enabled  = JsonSerializer.Deserialize<SensorActionSettings>("""{"showIcon":true}""", options);

            // Assert
            Assert.IsFalse(defaults.ShowIcon);
            Assert.IsTrue(enabled.ShowIcon);
        }

        /// <summary>
        /// Verifies that offline display names are normalized together with their identifiers.
        /// </summary>
        [TestMethod]
        public void Normalize_SelectionMetadata_TrimsAllValues()
        {
            // Arrange
            var settings = new SensorActionSettings
            {
                HardwareID   = "  hardware-id  ",
                HardwareName = "  Graphics Card  ",
                SensorID     = "  sensor-id  ",
                SensorName   = "  GPU Load  ",
            };

            // Act
            settings.Normalize();

            // Assert
            Assert.AreEqual("hardware-id"  , settings.HardwareID  );
            Assert.AreEqual("Graphics Card", settings.HardwareName);
            Assert.AreEqual("sensor-id"    , settings.SensorID    );
            Assert.AreEqual("GPU Load"     , settings.SensorName  );
        }

        #endregion
    }
}
