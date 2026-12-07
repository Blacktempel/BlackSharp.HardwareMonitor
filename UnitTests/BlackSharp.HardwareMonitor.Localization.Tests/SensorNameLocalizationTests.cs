// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Extensions;
using BlackSharp.Hardware.Localization;
using System.Globalization;
using System.Resources;

namespace BlackSharp.HardwareMonitor.Localization.Tests
{
    /// <summary>
    /// Verifies sensor-name localization and guarded resource lookup behavior.
    /// </summary>
    [TestClass]
    public sealed class SensorNameLocalizationTests
    {
        #region Public

        /// <summary>
        /// Verifies keyed, formatted, and invariant resource lookup.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the shared sensor resource culture.
        public void KeyedSensorNamesUseTheConfiguredCultureAndFormatArguments()
        {
            // Arrange
            var previousCulture = SensorNameTranslation.Culture;

            try
            {
                SensorNameTranslation.Culture = CultureInfo.GetCultureInfo("de-DE");

                // Act
                var localized = SensorNameTranslation.GetText(SensorNameKey.FanNumber, 7);
                var invariant = SensorNameTranslation.GetInvariantText(SensorNameKey.FanNumber, 7);
                var plain     = SensorNameTranslation.GetText(SensorNameKey.Temperature, Array.Empty<object>());

                // Assert
                StringAssert.Contains(localized, "7");

                Assert.AreEqual("Fan #7", invariant);

                Assert.IsFalse(string.IsNullOrWhiteSpace(plain));

                Assert.AreEqual(CultureInfo.GetCultureInfo("de-DE"), SensorNameTranslation.Culture);
            }
            finally
            {
                SensorNameTranslation.Culture = previousCulture;
            }
        }

        /// <summary>
        /// Verifies direct, indexed, compact, and unknown default-text lookup.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the shared sensor resource culture.
        public void DefaultSensorNamesTranslateRecognizedTextAndPreserveUnknownText()
        {
            // Arrange
            var previousCulture = SensorNameTranslation.Culture;

            try
            {
                SensorNameTranslation.Culture = CultureInfo.GetCultureInfo("de-DE");

                // Act and assert
                Assert.AreEqual(string.Empty, SensorNameTranslation.GetTextByDefaultText(null));
                Assert.AreEqual(string.Empty, SensorNameTranslation.GetTextByDefaultText(" ") );
                Assert.AreNotEqual("Temperature", SensorNameTranslation.GetTextByDefaultText("Temperature"));
                Assert.AreNotEqual("Fan #12", SensorNameTranslation.GetTextByDefaultText("Fan #12"));
                Assert.AreNotEqual("Core12 Temperature", SensorNameTranslation.GetTextByDefaultText("Core12 Temperature"));
                Assert.AreEqual("Unknown #12 Suffix", SensorNameTranslation.GetTextByDefaultText("Unknown #12 Suffix"));
                Assert.AreEqual("Completely unknown", SensorNameTranslation.GetTextByDefaultText("Completely unknown"));
            }
            finally
            {
                SensorNameTranslation.Culture = previousCulture;
            }
        }

        /// <summary>
        /// Verifies implicit construction and recursive localization arguments.
        /// </summary>
        [TestMethod]
        public void LocalizedSensorNameResolvesNestedArgumentsOnDemand()
        {
            // Arrange
            LocalizedSensorName fromKey    = SensorNameKey.Temperature;
            LocalizedSensorName fromText   = "Temperature";
            LocalizedSensorName nestedName = SensorNameKey.Fan;
            var combined = new LocalizedSensorName(
                SensorNameKey.CombinedName,
                nestedName,
                SensorNameKey.Temperature);

            // Act and assert
            Assert.AreEqual(fromKey.Text , fromKey.ToString() );
            Assert.AreEqual(fromText.Text, fromText.ToString());
            Assert.AreEqual(
                SensorNameTranslation.GetText(
                    SensorNameKey.CombinedName,
                    SensorNameTranslation.GetText(SensorNameKey.Fan),
                    SensorNameTranslation.GetText(SensorNameKey.Temperature)),
                combined.Text);
            Assert.AreEqual(string.Empty, LocalizedSensorName.FromDefaultText(null).Text);
        }

        /// <summary>
        /// Verifies resource-manager validation, fallback, and successful lookup.
        /// </summary>
        [TestMethod]
        public void ResourceManagerLookupValidatesAndFallsBackToTheResourceKey()
        {
            // Arrange
            var resourceManager = new ResourceManager(
                "BlackSharp.Hardware.Localization.Resources.SensorNames",
                typeof(SensorNameTranslation).Assembly);

            // Act and assert
            Assert.ThrowsExactly<ArgumentNullException>(
                () => ResourceManagerExtensions.GetStringOrKey(null, "Fan", CultureInfo.InvariantCulture));

            Assert.AreEqual(string.Empty     , resourceManager.GetStringOrKey(null, CultureInfo.InvariantCulture)             );
            Assert.AreEqual(string.Empty     , resourceManager.GetStringOrKey(string.Empty, CultureInfo.InvariantCulture)     );
            Assert.AreEqual("MissingResource", resourceManager.GetStringOrKey("MissingResource", CultureInfo.InvariantCulture));
            Assert.AreEqual("Fan"            , resourceManager.GetStringOrKey("Fan", CultureInfo.InvariantCulture)            );
        }

        #endregion
    }
}
