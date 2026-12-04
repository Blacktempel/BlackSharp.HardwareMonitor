// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Enums;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Provides localized names for optional seasonal decorations.
    /// </summary>
    public static class SpecialEffectNames
    {
        #region Public

        /// <summary>
        /// Gets the localized name of a seasonal decoration.
        /// </summary>
        /// <param name="kind">The decoration type.</param>
        /// <returns>The localized display name.</returns>
        public static string GetName(SpecialEffectKind kind) => kind switch
        {
            SpecialEffectKind.ValentinesDay => LanguageResources.SpecialEffectValentinesDay,
            SpecialEffectKind.Easter        => LanguageResources.SpecialEffectEaster,
            SpecialEffectKind.Halloween     => LanguageResources.SpecialEffectHalloween,
            SpecialEffectKind.Christmas     => LanguageResources.SpecialEffectChristmas,
            SpecialEffectKind.NewYearsEve   => LanguageResources.SpecialEffectNewYearsEve,
            SpecialEffectKind.NewYear       => LanguageResources.SpecialEffectNewYear,
            _                               => LanguageResources.SpecialEffectsAutomatic,
        };

        #endregion
    }
}
