// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Tests;
using System.Collections;
using System.Globalization;
using System.Resources;
using ApplicationCulture = BlackSharp.HardwareMonitor.Localization.Culture;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.Localization.Tests
{
    /// <summary>
    /// Verifies the behavior of culture.
    /// </summary>
    [TestClass]
    public sealed class CultureTests
    {
        #region Public

        /// <summary>
        /// Verifies that normalize falls back to default for unsupported cultures.
        /// </summary>
        [TestMethod]
        public void Normalize_FallsBackToDefaultForUnsupportedCultures()
        {
            // Act and assert
            Assert.AreEqual(ApplicationCulture.DefaultName, ApplicationCulture.Normalize("pt-BR")     );
            Assert.AreEqual("de-DE"                       , ApplicationCulture.Normalize("de-de")     );
            Assert.AreEqual("zh-Hans-CN"                  , ApplicationCulture.Normalize("zh-cn")     );
            Assert.AreEqual("zh-Hant-TW"                  , ApplicationCulture.Normalize("zh-hant-tw"));
        }

        /// <summary>
        /// Verifies that an effective language switch notifies observers once with the new resource culture.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public void SetCurrentNotifiesOnlyOnEffectiveCultureChanges()
        {
            // Arrange
            using var cultureScope = new TestCultureScope();

            ApplicationCulture.SetCurrent("en-US");

            int notifications = 0;
            CultureInfo observed = null;

            void RecordCulture(object sender, EventArgs e)
            {
                ++notifications;
                observed = ApplicationCulture.GetCurrent();
            }

            ApplicationCulture.Changed += RecordCulture;

            try
            {
                // Act
                ApplicationCulture.SetCurrent("de-DE");
                ApplicationCulture.SetCurrent("de-de");

                // Assert
                Assert.AreEqual(1, notifications);
                Assert.AreEqual("de-DE", observed?.Name);
                Assert.AreEqual("de-DE", CultureInfo.CurrentUICulture.Name);
            }
            finally
            {
                ApplicationCulture.Changed -= RecordCulture;
            }
        }

        /// <summary>
        /// Verifies that the system default uses a supported operating system language and otherwise falls back to
        /// English.
        /// </summary>
        [TestMethod]
        public void SystemDefaultUsesSupportedOperatingSystemLanguageAndEnglishFallback()
        {
            // Arrange
            var originalCulture = CultureInfo.CurrentUICulture;

            try
            {
                // Act and assert
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-AT");

                Assert.AreEqual("de-DE", ApplicationCulture.GetSystemDefaultName());

                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-GB");

                Assert.AreEqual("en-US", ApplicationCulture.GetSystemDefaultName());

                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");

                Assert.AreEqual("pt-PT", ApplicationCulture.GetSystemDefaultName());

                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-HK");

                Assert.AreEqual("zh-Hant-TW", ApplicationCulture.GetSystemDefaultName());

                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar-SA");

                Assert.AreEqual(ApplicationCulture.DefaultName, ApplicationCulture.GetSystemDefaultName());
            }
            finally
            {
                CultureInfo.CurrentUICulture = originalCulture;
            }
        }

        /// <summary>
        /// Verifies the translation keys and placeholders for every supported culture.
        /// </summary>
        [TestMethod]
        public void EveryNeutralResourceHasATranslationInEverySupportedCulture()
        {
            // Arrange
            var resourceManager = new ResourceManager(typeof(LanguageResources));
            var neutralValues = GetResourceValues(resourceManager, CultureInfo.InvariantCulture);

            // Compare each supported culture's resource set with the neutral resource set.
            foreach (var culture in ApplicationCulture.SupportedCultures
                .Where(culture => culture.Name != ApplicationCulture.DefaultName))
            {
                // Act
                var translatedValues = GetResourceValues(resourceManager, GetResourceCulture(culture.Name));

                // Assert
                CollectionAssert.AreEquivalent(
                    neutralValues.Keys.OrderBy(key => key).ToArray(),
                    translatedValues.Keys.OrderBy(key => key).ToArray(),
                    $"{resourceManager.BaseName}/{culture.Name}");

                // Compare the placeholders in each neutral and translated resource value.
                foreach (var entry in neutralValues)
                {
                    CollectionAssert.AreEquivalent(
                        GetPlaceholders(entry.Value),
                        GetPlaceholders(translatedValues[entry.Key]),
                        $"{resourceManager.BaseName}/{culture.Name}/{entry.Key}");
                }
            }
        }

        /// <summary>
        /// Verifies that neutral resources do not contain duplicate values.
        /// </summary>
        [TestMethod]
        public void NeutralResourcesDoNotContainDuplicateValues()
        {
            // Arrange
            var allowedDuplicateResourceKeyGroups = new HashSet<string>(
                StringComparer.Ordinal)
            {
                GetSourceGroupKey("EditConnectionHeader", "EditConnectionTitle"),
                GetSourceGroupKey("LocalConnectionProfileName", "LocalRoleHeader"),
            };

            // Act
            var resourceManager = new ResourceManager(typeof(LanguageResources));

            var duplicateValues = GetResourceValues(resourceManager, CultureInfo.InvariantCulture)
                .GroupBy(pair => pair.Value, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Where(group => !allowedDuplicateResourceKeyGroups.Contains(
                    GetSourceGroupKey(group.Select(pair => pair.Key).ToArray())))
                .Select(
                    group => group.Key + ": "
                        + string.Join(
                            ", ",
                            group
                                .Select(pair => pair.Key)
                                .OrderBy(key => key, StringComparer.Ordinal)))
                .ToArray();

            // Assert
            Assert.AreEqual(
                0,
                duplicateValues.Length,
                resourceManager.BaseName + ": "
                    + string.Join("; ", duplicateValues));
        }

        #endregion

        #region Private

        /// <summary>
        /// Verifies that get resource values.
        /// </summary>
        /// <param name="resourceManager">The resource manager used by the operation.</param>
        /// <param name="culture">The culture used by the operation.</param>
        /// <returns>The requested resource values.</returns>
        private static Dictionary<string, string> GetResourceValues(ResourceManager resourceManager, CultureInfo culture)
        {
            var resourceSet = resourceManager.GetResourceSet(culture, createIfNotExists: true, tryParents: false);

            Assert.IsNotNull(resourceSet);

            var values = new Dictionary<string, string>(StringComparer.Ordinal);

            // Copy every string resource entry into the comparison dictionary.
            foreach (DictionaryEntry entry in resourceSet)
            {
                var key   = entry.Key as string;
                var value = entry.Value as string;

                Assert.IsFalse(string.IsNullOrWhiteSpace(key));
                Assert.IsFalse(string.IsNullOrWhiteSpace(value));

                values.Add(key, value);
            }

            Assert.IsNotEmpty(values, resourceManager.BaseName + "/" + culture.Name);

            return values;
        }

        /// <summary>
        /// Verifies that get resource culture.
        /// </summary>
        /// <param name="cultureName">The culture name used by the operation.</param>
        /// <returns>The requested resource culture.</returns>
        private static CultureInfo GetResourceCulture(string cultureName)
        {
            return CultureInfo.GetCultureInfo(
                cultureName switch
                {
                    "zh-Hans-CN" => "zh-CN",
                    "zh-Hant-TW" => "zh-TW",
                    _            => cultureName,
                });
        }

        /// <summary>
        /// Verifies that get source group key.
        /// </summary>
        /// <param name="values">The values used by the operation.</param>
        /// <returns>The requested source group key.</returns>
        private static string GetSourceGroupKey(params string[] values)
        {
            return string.Join("\u001f", values .OrderBy(value => value, StringComparer.Ordinal));
        }

        /// <summary>
        /// Verifies that get placeholders.
        /// </summary>
        /// <param name="value">The value to use for get placeholders.</param>
        /// <returns>The requested placeholders entries.</returns>
        private static string[] GetPlaceholders(string value)
        {
            return System.Text.RegularExpressions.Regex.Matches(value, @"\{\d+(?::[^}]+)?\}")
                .Select(match => match.Value)
                .OrderBy(placeholder => placeholder, StringComparer.Ordinal)
                .ToArray();
        }

        #endregion
    }
}
