// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using HardwareMonitorCulture = BlackSharp.HardwareMonitor.Localization.Culture;
using PluginResources = BlackSharp.HardwareMonitor.StreamDeck.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.StreamDeck.Localization
{
    /// <summary>
    /// Selects and applies the language used by the plugin.
    /// </summary>
    internal static class PluginLocalization
    {
        #region Internal

        /// <summary>
        /// Gets the culture names in the order provided by the shared localization assembly.
        /// </summary>
        /// <returns>The supported culture names.</returns>
        internal static IReadOnlyList<string> GetSupportedCultures()
        {
            return HardwareMonitorCulture.SupportedCultures
                .Select(culture => culture.Name)
                .ToArray();
        }

        /// <summary>
        /// Applies an explicit culture or resolves automatic selection from Stream Deck and Windows.
        /// </summary>
        /// <param name="preference">The persisted culture name, or <c>auto</c>.</param>
        /// <param name="streamDeckLanguage">The language code supplied by Stream Deck.</param>
        /// <returns>The normalized supported culture name.</returns>
        internal static string Apply(string preference, string streamDeckLanguage)
        {
            var cultureName = string.Equals(preference, "auto", StringComparison.OrdinalIgnoreCase)
                ? ResolveAutomatic(streamDeckLanguage)
                : HardwareMonitorCulture.Normalize(preference);

            HardwareMonitorCulture.SetCurrent(cultureName);
            SetResourceCulture(cultureName);

            return cultureName;
        }

        /// <summary>
        /// Gets localized short labels for a normalized culture.
        /// </summary>
        /// <param name="cultureName">The normalized culture name.</param>
        /// <returns>The localized labels.</returns>
        internal static PluginStrings GetStrings(string cultureName)
        {
            SetResourceCulture(cultureName);

            return new PluginStrings(
                PluginResources.ActionConnecting,
                PluginResources.ActionOffline,
                PluginResources.ActionNoData);
        }

        /// <summary>
        /// Applies the normalized culture to Stream Deck-specific resources.
        /// </summary>
        /// <param name="cultureName">The culture name to apply.</param>
        internal static void SetResourceCulture(string cultureName)
        {
            var normalizedCultureName = HardwareMonitorCulture.Normalize(cultureName);

            PluginResources.Culture = CultureInfo.GetCultureInfo(normalizedCultureName);
        }

        #endregion

        #region Private

        /// <summary>
        /// Resolves the closest supported culture from Stream Deck and Windows language values.
        /// </summary>
        /// <param name="streamDeckLanguage">The Stream Deck application language code.</param>
        /// <returns>The normalized supported culture name.</returns>
        private static string ResolveAutomatic(string streamDeckLanguage)
        {
            var mapped = streamDeckLanguage switch
            {
                "de"    => "de-DE",
                "es"    => "es-ES",
                "fr"    => "fr-FR",
                "ja"    => "ja-JP",
                "ko"    => "ko-KR",
                "zh_CN" => "zh-Hans-CN",
                "zh_TW" => "zh-Hant-TW",
                _       => CultureInfo.CurrentUICulture.Name,
            };

            return HardwareMonitorCulture.Normalize(mapped);
        }

        #endregion
    }
}
