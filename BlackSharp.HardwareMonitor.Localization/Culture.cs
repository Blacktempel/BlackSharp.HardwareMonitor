// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Globalization;
using BlackSharp.Hardware.Localization;
using System.Globalization;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.Localization
{
    /// <summary>
    /// Provides the culture implementation used by the hardware monitoring system.
    /// </summary>
    public static class Culture
    {
        #region Fields

        /// <summary>
        /// Defines the default culture name.
        /// </summary>
        public const string DefaultName = "en-US";

        /// <summary>
        /// Stores the known culture aliases entries used by this component.
        /// </summary>
        private static readonly IReadOnlyDictionary<string, string> _cultureAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["zh-Hans-CN"] = "zh-CN",
                ["zh-Hant-TW"] = "zh-TW",
            };

        /// <summary>
        /// Stores the known supported culture names entries used by this component.
        /// </summary>
        private static readonly string[] _supportedCultureNames =
        [
            DefaultName,
            "de-DE",
            "cs-CZ",
            "da-DK",
            "es-ES",
            "fi-FI",
            "fr-FR",
            "id-ID",
            "it-IT",
            "ja-JP",
            "ko-KR",
            "nb-NO",
            "nl-NL",
            "pl-PL",
            "pt-PT",
            "ro-RO",
            "ru-RU",
            "sv-SE",
            "th-TH",
            "tr-TR",
            "uk-UA",
            "vi-VN",
            "zh-Hans-CN",
            "zh-Hant-TW",
        ];

        private static readonly IReadOnlyList<CultureItem> _supportedCultures =
            Array.AsReadOnly(
                _supportedCultureNames
                    .Select(name => new CultureItem(CultureInfo.GetCultureInfo(name)))
                    .ToArray());

        #endregion

        #region Properties

        /// <summary>
        /// Gets the supported cultures associated with this instance.
        /// </summary>
        public static IReadOnlyList<CultureItem> SupportedCultures => _supportedCultures;

        #endregion

        #region Public

        /// <summary>
        /// Gets the culture currently used for localized hardware monitoring resources.
        /// </summary>
        /// <returns>
        /// The current culture, or the configured default culture.
        /// </returns>
        public static CultureInfo GetCurrent()
        {
            return LanguageResources.Culture ?? CultureInfo.GetCultureInfo(DefaultName);
        }

        /// <summary>
        /// Gets the supported application culture that best matches the operating system UI culture.
        /// </summary>
        /// <returns>
        /// The matching supported culture name, or <see cref="DefaultName"/> when the operating system language is not
        /// supported.
        /// </returns>
        public static string GetSystemDefaultName()
        {
            var systemCulture = CultureInfo.CurrentUICulture;

            if (TryGetSupportedName(systemCulture.Name, out var supportedName))
            {
                return supportedName;
            }

            if (string.Equals(systemCulture.TwoLetterISOLanguageName, "zh", StringComparison.OrdinalIgnoreCase))
            {
                return IsTraditionalChinese(systemCulture)
                    ? "zh-Hant-TW"
                    : "zh-Hans-CN";
            }

            return _supportedCultureNames
                       .Select(CultureInfo.GetCultureInfo)
                       .FirstOrDefault(culture => string.Equals(
                           culture.TwoLetterISOLanguageName,
                           systemCulture.TwoLetterISOLanguageName,
                           StringComparison.OrdinalIgnoreCase))
                       ?.Name
                ?? DefaultName;
        }

        /// <summary>
        /// Determines whether the specified culture name is supported.
        /// </summary>
        /// <param name="cultureName">The culture name to check.</param>
        /// <returns>
        /// <see langword="true"/> when <paramref name="cultureName"/> identifies a supported culture or alias;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public static bool IsSupported(string cultureName)
        {
            return TryGetSupportedName(cultureName, out _);
        }

        /// <summary>
        /// Processes normalize for the culture component.
        /// </summary>
        /// <param name="cultureName">The culture name used by the operation.</param>
        /// <returns>The value produced by normalize.</returns>
        public static string Normalize(string cultureName)
        {
            return TryGetSupportedName(cultureName, out var supportedName)
                 ? supportedName
                 : DefaultName;
        }

        /// <summary>
        /// Sets the culture used for localized hardware monitoring resources.
        /// </summary>
        /// <param name="cultureName">
        /// The culture name to use. Unsupported names fall back to the default culture.
        /// </param>
        public static void SetCurrent(string cultureName)
        {
            var supportedName = Normalize(cultureName);
            var resourceName = _cultureAliases.TryGetValue(supportedName, out var alias)
                ? alias
                : supportedName;

            var culture = CultureInfo.GetCultureInfo(resourceName);
            var changed = !Equals(GetCurrent(), culture);

            LanguageResources   .Culture = culture;
            HardwareLocalization.Culture = culture;

            CultureUtilities.SetCurrent(culture);

            if (changed)
            {
                Changed?.Invoke(null, EventArgs.Empty);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Attempts to get supported name.
        /// </summary>
        /// <param name="cultureName">The culture name used by the operation.</param>
        /// <param name="supportedName">When this method returns, contains the supported name result.</param>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        private static bool TryGetSupportedName(string cultureName, out string supportedName)
        {
            supportedName = _supportedCultureNames.FirstOrDefault(
                name => string.Equals(name, cultureName, StringComparison.OrdinalIgnoreCase));

            if (supportedName is not null)
            {
                return true;
            }

            supportedName = _cultureAliases.FirstOrDefault(
                alias => string.Equals(alias.Value, cultureName, StringComparison.OrdinalIgnoreCase)).Key;

            return supportedName is not null;
        }

        /// <summary>
        /// Determines whether a Chinese culture uses traditional characters.
        /// </summary>
        /// <param name="culture">The Chinese culture to inspect.</param>
        /// <returns>
        /// <see langword="true"/> for traditional Chinese cultures; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsTraditionalChinese(CultureInfo culture)
        {
            var name = culture.Name;

            return name.Contains("Hant", StringComparison.OrdinalIgnoreCase)
                || name.Contains("CHT", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith("-HK", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith("-MO", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith("-TW", StringComparison.OrdinalIgnoreCase);
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when the effective resource culture changes.
        /// </summary>
        public static event EventHandler Changed;

        #endregion
    }
}
