// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Service.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Globalization;
using System.Text.Json;
using LanguageCulture = BlackSharp.HardwareMonitor.Localization.Culture;

namespace BlackSharp.HardwareMonitor.Service.Tests
{
    /// <summary>
    /// Verifies service settings persistence.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorServiceOptionsFilePersistenceTests
    {
        #region Public

        /// <summary>
        /// Verifies that persistence requires an explicit settings path.
        /// </summary>
        [TestMethod]
        public void PersistenceRequiresAnExplicitConfigurationPath()
        {
            // Act and assert
            Assert.ThrowsExactly<ArgumentException>(() => new HardwareMonitorServiceOptionsFilePersistence(" "));
            Assert.ThrowsExactly<InvalidOperationException>(() => HardwareMonitorServiceOptionsFilePersistence.Load(null));
        }

        /// <summary>
        /// Verifies the startup defaults for a missing service configuration.
        /// </summary>
        [TestMethod]
        public void LoadCreatesSettingsWithStartupDisabledAndInheritedLanguage()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();
            var path = Path.Combine(root.FullName, "configuration", "service.json");

            try
            {
                // Act
                var settings = HardwareMonitorServiceOptionsFilePersistence.Load(path);

                // Assert
                Assert.AreEqual(path, settings.ConfigurationPath);
                Assert.AreEqual(HardwareMonitorProtocolDefaults.Port, settings.Port);

                Assert.IsFalse(settings.StartWithOperatingSystem);
                Assert.AreEqual(HardwareMonitorServiceStartupPriority.Normal, settings.ServiceStartupPriority);
                Assert.AreEqual(string.Empty, settings.Language);

                using var json = JsonDocument.Parse(File.ReadAllText(path));

                Assert.IsFalse(json.RootElement.GetProperty("StartWithOperatingSystem").GetBoolean());

                Assert.AreEqual("Normal", json.RootElement.GetProperty("ServiceStartupPriority").GetString());
                Assert.AreEqual(string.Empty, json.RootElement.GetProperty("Language").GetString());

                Assert.IsFalse(json.RootElement.TryGetProperty("ConfigurationPath", out _));
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that inheritance uses the language from the sibling application settings.
        /// </summary>
        [TestMethod]
        public void ResolveApplicationLanguageUsesSiblingSettings()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();
            var path = Path.Combine(root.FullName, "service.json");

            try
            {
                File.WriteAllText(
                    HardwareMonitorConfigurationPaths.GetSettingsPath(root.FullName),
                    """{"Language":" DE-de ","Theme":"Dark","Other":{"Language":"fr-FR"}}""");

                // Act
                var language = HardwareMonitorServiceOptionsFilePersistence.ResolveApplicationLanguage(path);

                // Assert
                Assert.AreEqual("de-DE", language);
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that unusable application settings fall back to the installed UI culture.
        /// </summary>
        /// <param name="json">The application settings, or null for a missing file.</param>
        [TestMethod]
        [DataRow(null)]
        [DataRow("{")]
        [DataRow("[]")]
        [DataRow("""{"Other":{"Language":"de-DE"}}""")]
        [DataRow("""{"Language":5}""")]
        [DataRow("""{"Language":"unsupported"}""")]
        public void ResolveApplicationLanguageFallsBackForUnusableSettings(string json)
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();
            var path = Path.Combine(root.FullName, "service.json");

            var expectedLanguage = LanguageCulture.Normalize(CultureInfo.InstalledUICulture.Name);

            try
            {
                if (json != null)
                {
                    File.WriteAllText(HardwareMonitorConfigurationPaths.GetSettingsPath(root.FullName), json);
                }

                // Act
                var language = HardwareMonitorServiceOptionsFilePersistence.ResolveApplicationLanguage(path);

                // Assert
                Assert.AreEqual(expectedLanguage, language);
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that a remote settings change survives reloading the same service configuration.
        /// </summary>
        [TestMethod]
        public void SaveReplacesExistingSettingsWithoutSerializingTheLocalPath()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();
            var path = Path.Combine(root.FullName, "service.json");

            try
            {
                File.WriteAllText(path, """{"Port":45000,"LogLevel":"Warn","Language":"en-US"}""");

                var settings = HardwareMonitorServiceOptionsFilePersistence.Load(path);

                settings.Port                   = 45001;
                settings.Language               = "de-DE";
                settings.ServiceStartupPriority = HardwareMonitorServiceStartupPriority.High;

                var persistence = new HardwareMonitorServiceOptionsFilePersistence(path);

                // Act
                persistence.Save(settings);
                var reloaded = HardwareMonitorServiceOptionsFilePersistence.Load(path);

                // Assert
                Assert.AreEqual(45001, reloaded.Port);
                Assert.AreEqual(LogLevel.Warn, reloaded.LogLevel);
                Assert.AreEqual("de-DE", reloaded.Language);
                Assert.AreEqual(HardwareMonitorServiceStartupPriority.High, reloaded.ServiceStartupPriority);
                Assert.AreEqual(path, reloaded.ConfigurationPath);

                using var json = JsonDocument.Parse(File.ReadAllText(path));
                Assert.AreEqual("Warn", json.RootElement.GetProperty("LogLevel").GetString());
                Assert.AreEqual("High", json.RootElement.GetProperty("ServiceStartupPriority").GetString());

                Assert.IsFalse(json.RootElement.TryGetProperty("ConfigurationPath", out _));
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that an invalid settings document is not overwritten with defaults.
        /// </summary>
        [TestMethod]
        public void LoadPreservesInvalidConfigurationForDiagnosis()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();
            var path = Path.Combine(root.FullName, "service.json");

            try
            {
                File.WriteAllText(path, "null");

                // Act and assert
                Assert.ThrowsExactly<InvalidOperationException>(() => HardwareMonitorServiceOptionsFilePersistence.Load(path));

                // Assert
                Assert.AreEqual("null", File.ReadAllText(path));
            }
            finally
            {
                root.Delete(true);
            }
        }

        #endregion
    }
}
