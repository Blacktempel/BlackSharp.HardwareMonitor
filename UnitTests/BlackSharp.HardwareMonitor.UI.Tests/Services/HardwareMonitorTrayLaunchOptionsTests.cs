// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies standalone tray arguments and loading the tray log threshold.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorTrayLaunchOptionsTests
    {
        #region Public

        /// <summary>
        /// Verifies the default endpoint and settings path.
        /// </summary>
        [TestMethod]
        public void ParseDefaultsToTheLocalServiceConfiguration()
        {
            // Arrange
            var expectedPath = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(
                HardwareMonitorStoragePaths.GetConfigurationDirectory());

            // Act
            var options = HardwareMonitorTrayLaunchOptions.Parse(Array.Empty<string>());

            // Assert
            Assert.AreEqual(expectedPath, options.ConfigurationPath);
            Assert.AreEqual(HardwareMonitorProtocolDefaults.Port, options.Port);
            Assert.IsFalse(options.UseTLS);
        }

        /// <summary>
        /// Verifies that launch arguments preserve an explicit configuration and TLS requirement.
        /// </summary>
        [TestMethod]
        public void ParseResolvesExplicitSettingsAndEndpoint()
        {
            // Arrange
            var path = Path.Combine("MOSAIC Test", ".", "service.json");
            string[] arguments = ["--config", path, "--port", "65535", "--tls", "True"];

            // Act
            var options = HardwareMonitorTrayLaunchOptions.Parse(arguments);

            // Assert
            Assert.AreEqual(Path.GetFullPath(path), options.ConfigurationPath);
            Assert.AreEqual(65535, options.Port);
            Assert.IsTrue(options.UseTLS);
        }

        /// <summary>
        /// Verifies that invalid endpoints and nonstandard switches are rejected.
        /// </summary>
        /// <param name="argument">The launcher switch.</param>
        /// <param name="value">The switch value.</param>
        [DataRow("--port", "0")]
        [DataRow("--port", "65536")]
        [DataRow("--port", "invalid")]
        [DataRow("--tls", "on")]
        [DataRow("--endpoint", "localhost")]
        [TestMethod]
        public void ParseRejectsUnsupportedOrInvalidSettings(string argument, string value)
        {
            // Arrange
            string[] arguments = [argument, value];

            // Act and assert
            Assert.ThrowsExactly<ArgumentException>(() => HardwareMonitorTrayLaunchOptions.Parse(arguments));
        }

        /// <summary>
        /// Verifies that a launcher switch requires its value.
        /// </summary>
        [TestMethod]
        public void ParseRejectsMissingValues()
        {
            // Arrange
            string[] arguments = ["--config"];

            // Act and assert
            Assert.ThrowsExactly<ArgumentException>(() => HardwareMonitorTrayLaunchOptions.Parse(arguments));
        }

        /// <summary>
        /// Verifies parsing of named and numeric log thresholds. Invalid or missing data uses the default.
        /// </summary>
        /// <param name="content">The contents of the service configuration, or null for a missing file.</param>
        /// <param name="expected">The expected minimum severity.</param>
        [DataRow("{\"LogLevel\":\"wArN\"}", LogLevel.Warn)]
        [DataRow("{\"LogLevel\":3}", LogLevel.Info)]
        [DataRow("{\"LogLevel\":999}", LogLevel.Error)]
        [DataRow("{\"LogLevel\":\"verbose\"}", LogLevel.Error)]
        [DataRow("{}", LogLevel.Error)]
        [DataRow("[1,2]", LogLevel.Error)]
        [DataRow("{", LogLevel.Error)]
        [DataRow(null, LogLevel.Error)]
        [TestMethod]
        public void LogThresholdFallsBackToErrorForUnusableSettings(string content, LogLevel expected)
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var configurationPath = Path.Combine(directory.FullName, "service.json");

                if (content != null)
                {
                    File.WriteAllText(configurationPath, content);
                }

                // Act
                var actual = HardwareMonitorTrayLogLevelReader.Read(configurationPath);

                // Assert
                Assert.AreEqual(expected, actual);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion
    }
}
