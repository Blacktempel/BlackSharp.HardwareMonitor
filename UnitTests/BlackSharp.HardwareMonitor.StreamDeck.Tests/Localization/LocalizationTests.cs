// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Localization;
using System.Collections;
using System.Globalization;
using PluginResources = BlackSharp.HardwareMonitor.StreamDeck.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Localization
{
    /// <summary>
    /// Verifies complete internal localization coverage.
    /// </summary>
    [TestClass]
    public sealed class LocalizationTests
    {
        #region Public

        /// <summary>
        /// Verifies that all 24 supported cultures have complete plugin strings.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application and plugin cultures.
        public void Create_AllSupportedCultures_ReturnsCompleteTranslations()
        {
            // Arrange
            using var cultureScope = new PluginTestCultureScope();

            var cultures = PluginLocalization.GetSupportedCultures();

            // Act
            var translations = cultures
                .Select(culture =>
                {
                    PluginLocalization.Apply(culture, "en");

                    return InspectorLocalization.Create(culture);
                })
                .ToArray();

            // Assert
            Assert.HasCount(24, cultures);

            Assert.IsTrue(translations.All(items => items.Count >= 40));
            Assert.IsTrue(translations.All(items => items.ContainsKey("none")));
            Assert.IsTrue(translations.All(items => items.Values.All(value => !string.IsNullOrWhiteSpace(value))));
        }

        /// <summary>
        /// Verifies that every supported culture defines its complete Stream Deck resource set directly.
        /// </summary>
        [TestMethod]
        public void Resources_AllSupportedCultures_DefineCompleteSatelliteResourceSets()
        {
            // Arrange
            var cultures = PluginLocalization.GetSupportedCultures();
            var neutralResourceSet = PluginResources.ResourceManager.GetResourceSet(
                CultureInfo.InvariantCulture,
                true,
                false);
            var expectedKeys = GetResourceKeys(neutralResourceSet);

            // Act and assert
            foreach (var cultureName in cultures.Where(name => name != "en-US"))
            {
                var resourceSet = PluginResources.ResourceManager.GetResourceSet(
                    CultureInfo.GetCultureInfo(cultureName),
                    true,
                    false);

                CollectionAssert.AreEquivalent(
                    expectedKeys,
                    GetResourceKeys(resourceSet),
                    $"The Stream Deck resource set for '{cultureName}' is incomplete.");
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Gets all non-empty string resource keys from a resource set.
        /// </summary>
        /// <param name="resourceSet">The resource set to inspect.</param>
        /// <returns>The resource keys.</returns>
        private static string[] GetResourceKeys(System.Resources.ResourceSet resourceSet)
        {
            Assert.IsNotNull(resourceSet);

            return resourceSet
                .Cast<DictionaryEntry>()
                .Where(entry => entry.Key is string && entry.Value is string value && !string.IsNullOrWhiteSpace(value))
                .Select(entry => (string)entry.Key)
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToArray();
        }

        #endregion
    }
}
