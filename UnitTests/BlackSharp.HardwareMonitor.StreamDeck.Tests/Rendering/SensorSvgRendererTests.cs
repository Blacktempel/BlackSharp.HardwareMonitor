// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Actions;
using BlackSharp.HardwareMonitor.StreamDeck.Connections;
using BlackSharp.HardwareMonitor.StreamDeck.Localization;
using BlackSharp.HardwareMonitor.StreamDeck.Rendering;
using BlackSharp.HardwareMonitor.StreamDeck.Telemetry;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Text;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Rendering
{
    /// <summary>
    /// Verifies adaptive SVG generation and semantic thresholds.
    /// </summary>
    [TestClass]
    public sealed class SensorSvgRendererTests
    {
        #region Public

        /// <summary>
        /// Verifies that an encoder render uses the required canvas and escapes sensor text.
        /// </summary>
        [TestMethod]
        public void Render_EncoderSensor_UsesEncoderCanvasAndEscapesText()
        {
            // Arrange
            var context = new SensorRenderContext
            {
                Settings = new SensorActionSettings(),
                Sensor = new SensorDescriptor
                {
                    HardwareName = "CPU & Package",
                    SensorName   = "Core <Max>",
                    SensorKind   = SensorKind.Temperature,
                    Value        = 72.25,
                    Unit         = "°C",
                },
                Status  = SensorVisualStatus.Normal,
                History = [65, 69, 72.25],
            };

            // Act
            var result = SensorSvgRenderer.Render(context, SensorRenderTarget.Encoder);

            // Assert
            StringAssert.Contains(result, "viewBox=\"0 0 200 100\"");
            StringAssert.Contains(result, "Core &lt;Max&gt;");
            StringAssert.Contains(result, "CPU &amp; Package");
        }

        /// <summary>
        /// Verifies standard and inverted critical-threshold comparisons.
        /// </summary>
        [TestMethod]
        public void GetThresholdStatus_ConfiguredCriticalThreshold_UsesComparisonDirection()
        {
            // Arrange
            var settings = new SensorActionSettings { WarningThreshold = 70, CriticalThreshold = 90 };

            // Act
            var standard = SensorSvgRenderer.GetThresholdStatus(95, settings);
            settings.InvertThresholds  = true;
            settings.WarningThreshold  = 30;
            settings.CriticalThreshold = 10;
            var inverted = SensorSvgRenderer.GetThresholdStatus(5, settings);

            // Assert
            Assert.AreEqual(SensorVisualStatus.Critical, standard);
            Assert.AreEqual(SensorVisualStatus.Critical, inverted);
        }

        /// <summary>
        /// Verifies that a single constant sample produces an immediately visible graph line.
        /// </summary>
        [TestMethod]
        public void Render_ValueAndGraphWithSingleSample_DrawsFullWidthGraph()
        {
            // Arrange
            var context = new SensorRenderContext
            {
                Settings = new SensorActionSettings { ViewMode = SensorViewMode.ValueAndGraph },
                Sensor = new SensorDescriptor
                {
                    HardwareName = "Power Supply",
                    SensorName   = "Temperature",
                    SensorKind   = SensorKind.Temperature,
                    Value        = 35,
                    Unit         = "°C",
                },
                Status  = SensorVisualStatus.Normal,
                History = [35],
            };

            // Act
            var result = SensorSvgRenderer.Render(context, SensorRenderTarget.Key);

            // Assert
            StringAssert.Contains(result, "M8 117L136 117");
        }

        /// <summary>
        /// Verifies that unchanged sensor timestamps still accumulate values from newer connection snapshots.
        /// </summary>
        [TestMethod]
        public void Render_UnchangedTimestampAccumulatesHistory()
        {
            // Arrange
            var sensorTimestamp = new DateTime(2026, 8, 20, 12, 0, 0, DateTimeKind.Utc);
            var settings = new SensorActionSettings
            {
                HardwareID = "hardware",
                SensorID   = "sensor",
            };

            var instance       = new SensorActionInstance("context", "device", SensorRenderTarget.Key, settings);
            var firstSnapshot  = CreateConnectionSnapshot(30, sensorTimestamp, sensorTimestamp);
            var secondSnapshot = CreateConnectionSnapshot(50, sensorTimestamp, sensorTimestamp.AddSeconds(1));

            // Act
            var strings = PluginLocalization.GetStrings("en-US");

            _ = instance.Render(firstSnapshot, strings);
            var dataUrl = instance.Render(secondSnapshot, strings);
            var svg     = Encoding.UTF8.GetString(Convert.FromBase64String(dataUrl["data:image/svg+xml;base64,".Length..]));

            // Assert
            StringAssert.Contains(svg, "M8 133L136 101");
        }

        /// <summary>
        /// Verifies that service warnings color an action and local critical thresholds take priority.
        /// </summary>
        [TestMethod]
        public void Render_ServiceWarningUsesWarningColorUntilCleared()
        {
            // Arrange
            var settings = new SensorActionSettings
            {
                HardwareID        = "hardware",
                SensorID          = "sensor",
                WarningThreshold  = 90,
                CriticalThreshold = 100,
            };

            var rule = new SensorWarningRule
            {
                ID         = "service-rule",
                HardwareID = "hardware",
                SensorID   = "sensor",
            };

            var instance = new SensorActionInstance("context", "device", SensorRenderTarget.Key, settings);
            var timestamp = new DateTime(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc);

            var active  = CreateConnectionSnapshot(50  , timestamp, timestamp              , [rule], [rule.ID]);
            var cleared = CreateConnectionSnapshot(50  , timestamp, timestamp.AddSeconds(1), [rule], Array.Empty<string>());
            var missing = CreateConnectionSnapshot(null, timestamp, timestamp.AddSeconds(2), [rule], [rule.ID]);

            var strings = PluginLocalization.GetStrings("en-US");

            // Act
            var warningSvg = DecodeSvg(instance.Render(active , strings));
            var normalSvg  = DecodeSvg(instance.Render(cleared, strings));

            settings.CriticalThreshold = 40;

            var criticalSvg = DecodeSvg(instance.Render(active , strings));
            var missingSvg  = DecodeSvg(instance.Render(missing, strings));

            // Assert
            StringAssert.Contains(warningSvg , $"fill=\"{settings.WarningColor}\"");
            StringAssert.Contains(normalSvg  , $"fill=\"{settings.AccentColor}\"");
            StringAssert.Contains(criticalSvg, $"fill=\"{settings.CriticalColor}\"");
            StringAssert.Contains(missingSvg , $"fill=\"{settings.WarningColor}\"");
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a connected snapshot containing one selected temperature sensor.
        /// </summary>
        /// <param name="value">The sensor value, or <see langword="null"/> when no reading is available.</param>
        /// <param name="sensorTimestampUtc">The deliberately stable sensor timestamp.</param>
        /// <param name="connectionTimestampUtc">The connection observation timestamp.</param>
        /// <param name="warningRules">The service warning rule definitions.</param>
        /// <param name="activeWarningRuleIDs">The active service warning rule identifiers.</param>
        /// <returns>The connected test snapshot.</returns>
        private static ConnectionSnapshot CreateConnectionSnapshot(
            double? value,
            DateTime sensorTimestampUtc,
            DateTime connectionTimestampUtc,
            IReadOnlyList<SensorWarningRule> warningRules = null,
            IReadOnlyList<string> activeWarningRuleIDs = null)
        {
            return new ConnectionSnapshot
            {
                State                      = ConnectionState.Connected,
                TimestampUtc               = connectionTimestampUtc,
                SensorWarningRules         = warningRules ?? Array.Empty<SensorWarningRule>(),
                ActiveSensorWarningRuleIDs = activeWarningRuleIDs ?? Array.Empty<string>(),
                Hardware                   = new HardwareMonitorSnapshot
                {
                    TimestampUtc = connectionTimestampUtc,
                    Hardware =
                    [
                        new HardwareModel
                        {
                            HardwareID = "hardware",
                            Name       = "Power Supply",
                            Sensors =
                            [
                                new SensorModel
                                {
                                    SensorID     = "sensor",
                                    Name         = "Temperature",
                                    SensorKind   = SensorKind.Temperature,
                                    Value        = value,
                                    Unit         = "°C",
                                    TimestampUtc = sensorTimestampUtc,
                                },
                            ],
                        },
                    ],
                },
            };
        }

        /// <summary>
        /// Decodes an SVG image data URL.
        /// </summary>
        /// <param name="dataUrl">The SVG image data URL.</param>
        /// <returns>The SVG markup.</returns>
        private static string DecodeSvg(string dataUrl)
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(dataUrl["data:image/svg+xml;base64,".Length..]));
        }

        #endregion
    }
}
