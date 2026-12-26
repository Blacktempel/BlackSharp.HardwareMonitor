// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.UI.Services;
using System.Net;
using System.Text.RegularExpressions;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Checks the contents of standalone HTML reports.
    /// </summary>
    [TestClass]
    public sealed class HardwareHTMLReportTests
    {
        #region Public

        /// <summary>
        /// Verifies that the HTML report preserves every section of the original report.
        /// </summary>
        [TestMethod]
        public void BuildPreservesEveryReportSection()
        {
            // Arrange
            const string Report = "BlackSharp Hardware Report\r\nGeneratedUtc: 2026-01-01T12:00:00Z\r\n\r\n"
                                + "ExecutionContext\n    Process: Example\nHAWK\r    State: Active\r"
                                + "Hardware: Display adapter\r\n    ID: gpu/0\r\n    HardwareType: GPU\r\n"
                                + "    - Sensor\r\n        Name: Temperature\r\n        Value: 42\r\n        Unit: °C\r\n"
                                + "Hardware: Processor\n    ID: cpu/0\n    HardwareType: CPU\n"
                                + "    HardwareType: Nested detail\nSMBIOS\n    Version: 3.7\n"
                                + "HardwareMonitorServiceConfiguration\n    Port: 1234\n\n"
                                + "HardwareMonitorClientConfiguration\n    Location: München  ";

            // Act
            var html = HardwareHTMLReport.Build(Report);

            // Assert
            Assert.AreEqual(Report, ReadReportText(html));

            Assert.Contains("data-kind=\"GPU\"", html);
            Assert.Contains("data-kind=\"CPU\"", html);
            Assert.Contains("data-kind=\"Firmware\"", html);
            Assert.Contains("<strong>Display adapter</strong>", html);
            Assert.Contains("<strong>HardwareMonitorServiceConfiguration</strong>", html);
            Assert.Contains("<strong>HardwareMonitorClientConfiguration</strong>", html);
        }

        /// <summary>
        /// Verifies that the HTML report assigns the correct headers to each device section.
        /// </summary>
        [TestMethod]
        public void BuildAssignsHeadersToTheFollowingDevice()
        {
            // Arrange
            var separator = new string('=', 80);
            var display   = "Hardware: Display\r\n  HardwareType: Display\r\n  Information\r\n    - Information\r\n\r\n";
            var firmware  = separator + "\r\n" + new string('=', 36) + " SMBIOS " + new string('=', 36) + "\r\n"
                          + separator + "\r\n\r\nHardware: SMBIOS\r\n  HardwareType: Firmware\r\n\r\n";
            var cpu       = separator + "\r\n\r\nHardware: CPU\r\n  HardwareType: CPU\r\n";

            // Act
            var html     = HardwareHTMLReport.Build(display + firmware + cpu);
            var sections = Regex.Matches(html, "<pre><span>(.*?)</span></pre>", RegexOptions.Singleline);

            // Assert
            CollectionAssert.AreEqual(
                new[] { display, firmware, cpu },
                sections.Select(section => WebUtility.HtmlDecode(section.Groups[1].Value)).ToArray());

            Assert.Contains("data-kind=\"Display\"", html);
            Assert.Contains("data-kind=\"Firmware\"", html);
            Assert.IsFalse(html.Contains("<header>\n        <svg", StringComparison.Ordinal));
        }

        /// <summary>
        /// Verifies that the HTML report escapes any text that could be interpreted as HTML or JavaScript.
        /// </summary>
        [TestMethod]
        public void BuildEscapesReportFieldsInTextAndAttributes()
        {
            // Arrange
            const string Report = "Hardware: </strong><script>alert(1)</script>\n"
                                + "    ID: </pre><img src=\"https://example.invalid\">\n"
                                + "    HardwareType: GPU\" onclick=\"alert(2)\n"
                                + "    Info: &amp; {{REPORT}} {{TEXT}} </script>\n";

            // Act
            var html = HardwareHTMLReport.Build(Report);

            // Assert
            Assert.AreEqual(Report, ReadReportText(html));
            Assert.AreEqual(1, Regex.Matches(html, "<script>").Count);
            Assert.AreEqual(1, Regex.Matches(html, "</script>").Count);

            Assert.IsFalse(html.Contains("<img", StringComparison.Ordinal));
            Assert.IsFalse(html.Contains(" onclick=\"", StringComparison.Ordinal));

            Assert.Contains("&lt;/pre&gt;", html);
        }

        /// <summary>
        /// Verifies that the HTML report includes offline controls even when the report is empty.
        /// </summary>
        [TestMethod]
        public void BuildIncludesOfflineControlsForEmptyReports()
        {
            // Arrange
            var report = string.Empty;

            // Act
            var html = HardwareHTMLReport.Build(report);

            // Assert
            Assert.Contains("<pre><span></span></pre>", html);
            Assert.Contains("default-src 'none'"      , html);
            Assert.Contains("type=\"search\""         , html);
            Assert.Contains("id=\"navigation\""       , html);
            Assert.Contains("id=\"expand\""           , html);

            Assert.IsFalse(html.Contains(" src=", StringComparison.Ordinal));
            Assert.IsFalse(html.Contains(" href=", StringComparison.Ordinal));
            Assert.IsFalse(html.Contains("{{", StringComparison.Ordinal));
        }

        #endregion

        #region Private

        /// <summary>
        /// Decodes the original text from each section in document order.
        /// </summary>
        /// <param name="html">The generated HTML document.</param>
        /// <returns>The concatenated report text.</returns>
        private static string ReadReportText(string html)
        {
            var sections = Regex.Matches(html, "<pre><span>(.*?)</span></pre>", RegexOptions.Singleline);

            return string.Concat(sections.Select(section => WebUtility.HtmlDecode(section.Groups[1].Value)));
        }

        #endregion
    }
}
