// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Actions;
using BlackSharp.HardwareMonitor.StreamDeck.Connections;
using BlackSharp.HardwareMonitor.StreamDeck.Localization;
using BlackSharp.HardwareMonitor.StreamDeck.Rendering;
using BlackSharp.HardwareMonitor.StreamDeck.Telemetry;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Globalization;
using System.Text;
using System.Xml.Linq;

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
        /// Verifies the label bounds and text anchor on a key with or without an icon.
        /// </summary>
        /// <param name="showIcon">Whether the key renders the sensor icon.</param>
        /// <param name="left">The expected label area's left coordinate.</param>
        /// <param name="width">The expected label area width.</param>
        /// <param name="labelX">The expected text anchor coordinate.</param>
        /// <param name="anchor">The expected SVG text anchor.</param>
        [TestMethod]
        [DataRow(true , "34", "102", "34", "start")]
        [DataRow(false, "8" , "128", "72", "middle")]
        public void Render_KeyLabels_UseSeparateLabelArea(bool showIcon, string left, string width, string labelX, string anchor)
        {
            // Arrange
            var context = new SensorRenderContext
            {
                Settings = new SensorActionSettings { ShowIcon = showIcon },
                Sensor   = new SensorDescriptor
                {
                    HardwareName = "Wide Hardware Name For Testing",
                    SensorName   = "Wide Sensor Name For Testing",
                    SensorKind   = SensorKind.Temperature,
                    Value        = 40,
                },
            };

            // Act
            var svg = XElement.Parse(SensorSvgRenderer.Render(context, SensorRenderTarget.Key));

            // Assert
            var ns        = svg.Name.Namespace;
            var labelArea = svg.Descendants(ns + "clipPath").Single();
            var bounds    = labelArea.Element(ns + "rect");
            var labels    = svg.Elements(ns + "g").Single(group => (string)group.Attribute("clip-path") == "url(#labels)");

            Assert.AreEqual("labels", (string)labelArea.Attribute("id"));
            Assert.AreEqual(left, (string)bounds.Attribute("x"));
            Assert.AreEqual(width, (string)bounds.Attribute("width"));

            Assert.HasCount(2, labels.Elements(ns + "text"));

            Assert.IsTrue(labels.Elements(ns + "text").All(label =>
                (string)label.Attribute("x") == labelX && (string)label.Attribute("text-anchor") == anchor));

            Assert.AreEqual(showIcon, svg.Elements(ns + "g").Any(group => group.Attribute("transform") != null));
        }

        /// <summary>
        /// Verifies that both encoder graph modes draw history across the inner canvas width.
        /// </summary>
        /// <param name="graphFocused">Whether the encoder uses the graph-focused mode.</param>
        /// <param name="graphTop">The expected vertical coordinate of the highest sample.</param>
        [TestMethod]
        [DataRow(false, "67")]
        [DataRow(true , "60")]
        public void Render_EncoderHistory_SpansInnerCanvasWidth(bool graphFocused, string graphTop)
        {
            // Arrange
            var context = new SensorRenderContext
            {
                Settings = new SensorActionSettings { ViewMode = graphFocused ? SensorViewMode.GraphFocused : SensorViewMode.ValueAndGraph },
                Sensor   = new SensorDescriptor
                {
                    HardwareName = "Hardware",
                    SensorName   = "Sensor",
                    Value        = 40,
                },
                History = [30, 40],
            };

            // Act
            var result = SensorSvgRenderer.Render(context, SensorRenderTarget.Encoder);

            // Assert
            StringAssert.Contains(result, $"d=\"M8 91L192 {graphTop}\"");
            StringAssert.Contains(result, "<line x1=\"8\" y1=\"91\" x2=\"192\" y2=\"91\"");
        }

        /// <summary>
        /// Verifies that hidden labels increase graph height. A single label uses the first baseline.
        /// </summary>
        /// <param name="isKey">Whether to render a keypad key.</param>
        /// <param name="showSensor">Whether to render the sensor label.</param>
        /// <param name="showHardware">Whether to render the hardware label.</param>
        /// <param name="graphFocused">Whether to use the graph-focused mode.</param>
        /// <param name="graphTop">The upper graph coordinate before accounting for icon clearance.</param>
        [TestMethod]
        [DataRow(true , false, true , false, 86)]
        [DataRow(true , true , false, false, 86)]
        [DataRow(true , false, false, false, 71)]
        [DataRow(false, false, true , false, 55)]
        [DataRow(false, true , false, false, 55)]
        [DataRow(false, false, false, false, 43)]
        [DataRow(true , true , false, true , 46)]
        [DataRow(true , false, false, true , 31)]
        [DataRow(false, true , false, true , 48)]
        [DataRow(false, false, false, true , 36)]
        public void Render_HiddenLabels_ReflowGraphAndRemainingLabel(bool isKey, bool showSensor, bool showHardware, bool graphFocused, int graphTop)
        {
            // Arrange
            var context = new SensorRenderContext
            {
                Settings = new SensorActionSettings
                {
                    ShowSensorName   = showSensor,
                    ShowHardwareName = showHardware,
                    ViewMode         = graphFocused ? SensorViewMode.GraphFocused : SensorViewMode.ValueAndGraph,
                },
                Sensor = new SensorDescriptor
                {
                    HardwareName = "Hardware",
                    SensorName   = "Sensor",
                    Value        = 40,
                },
                History = [30, 40],
            };

            // Act
            var artwork = SensorSvgRenderer.Render(context, isKey ? SensorRenderTarget.Key : SensorRenderTarget.Encoder);

            // Assert
            var svg        = XElement.Parse(artwork);
            var ns         = svg.Name.Namespace;
            var labelGroup = svg.Elements(ns + "g").SingleOrDefault(group => (string)group.Attribute("clip-path") == "url(#labels)");
            var graphRight = isKey ? 136 : 192;
            var graphBase  = isKey ? (graphFocused ? 132 : 133) : 91;
            var path       = (string)svg.Elements(ns + "path").Single(element => (string)element.Attribute("stroke-width") == "2.2").Attribute("d");
            var points     = path.Split(' ');
            var actualTop  = double.Parse(points[2], CultureInfo.InvariantCulture);

            Assert.AreEqual("M8", points[0]);
            Assert.AreEqual($"{graphBase}L{graphRight}", points[1]);
            Assert.IsGreaterThanOrEqualTo((double)graphTop, actualTop);
            Assert.IsLessThanOrEqualTo(graphTop + (showSensor || showHardware ? 5d : 0d), actualTop);

            if (showSensor || showHardware)
            {
                Assert.IsNotNull(labelGroup);

                var label = labelGroup.Elements(ns + "text").Single();

                Assert.AreEqual(showSensor ? "Sensor" : "Hardware", label.Value);
                Assert.AreEqual("22", (string)label.Attribute("y"));
            }
            else
            {
                Assert.IsNull(labelGroup);
            }
        }

        /// <summary>
        /// Verifies that a value-only reading grows when labels are hidden. The icon retains a separate column.
        /// </summary>
        /// <param name="isKey">Whether to render a keypad key.</param>
        /// <param name="showIcon">Whether to render the icon.</param>
        /// <param name="valueX">The expected horizontal coordinate of the reading.</param>
        [TestMethod]
        [DataRow(true , true , "34")]
        [DataRow(true , false, "72")]
        [DataRow(false, true , "37")]
        [DataRow(false, false, "100")]
        public void Render_ValueOnlyWithHiddenLabels_ExpandsReading(bool isKey, bool showIcon, string valueX)
        {
            // Arrange
            var settings = new SensorActionSettings { ShowIcon = showIcon, ViewMode = SensorViewMode.ValueOnly };
            var context = new SensorRenderContext
            {
                Settings = settings,
                Sensor = new SensorDescriptor
                {
                    HardwareName = "Hardware",
                    SensorName   = "Sensor",
                    Value        = 40,
                },
            };

            var target = isKey ? SensorRenderTarget.Key : SensorRenderTarget.Encoder;

            // Act
            var withLabels = XElement.Parse(SensorSvgRenderer.Render(context, target));

            settings.ShowSensorName   = false;
            settings.ShowHardwareName = false;

            var withoutLabels = XElement.Parse(SensorSvgRenderer.Render(context, target));

            // Assert
            var ns       = withoutLabels.Name.Namespace;
            var previous = withLabels.Elements(ns + "text").Single();
            var reading  = withoutLabels.Elements(ns + "text").Single();

            Assert.IsGreaterThan((int)previous.Attribute("font-size"), (int)reading.Attribute("font-size"));

            Assert.IsLessThan(double.Parse((string)previous.Attribute("y"), CultureInfo.InvariantCulture),
                double.Parse((string)reading.Attribute("y"), CultureInfo.InvariantCulture));

            Assert.AreEqual(valueX, (string)reading.Attribute("x"));
            Assert.AreEqual(showIcon ? "start" : "middle", (string)reading.Attribute("text-anchor"));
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
