// SPDX-License-Identifier: MPL-2.0

using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;
using PluginResources = BlackSharp.HardwareMonitor.StreamDeck.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.StreamDeck.Localization
{
    /// <summary>
    /// Builds the property inspector's translation map from shared and plugin-specific resources.
    /// </summary>
    internal static class InspectorLocalization
    {
        #region Internal

        /// <summary>
        /// Creates the complete translation payload for the active culture.
        /// </summary>
        /// <param name="cultureName">The normalized active culture name.</param>
        /// <returns>A stable key-to-text translation map.</returns>
        internal static IReadOnlyDictionary<string, string> Create(string cultureName)
        {
            PluginLocalization.SetResourceCulture(cultureName);

            var result = new Dictionary<string, string>();

            Add(result, "title"               , PluginResources.InspectorTitle                             );
            Add(result, "sensor"              , PluginResources.InspectorSensor                            );
            Add(result, "search"              , PluginResources.InspectorSearch                            );
            Add(result, "layout"              , PluginResources.InspectorLayout                            );
            Add(result, "valueGraph"          , PluginResources.InspectorValueGraph                        );
            Add(result, "valueOnly"           , PluginResources.InspectorValueOnly                         );
            Add(result, "graphFocused"        , PluginResources.InspectorGraphFocused                      );
            Add(result, "display"             , PluginResources.InspectorDisplay                           );
            Add(result, "showHardware"        , PluginResources.InspectorShowHardware                      );
            Add(result, "showSensor"          , PluginResources.InspectorShowSensor                        );
            Add(result, "showUnit"            , PluginResources.InspectorShowUnit                          );
            Add(result, "showIcon"            , PluginResources.InspectorShowIcon                          );
            Add(result, "similarMatches"      , PluginResources.InspectorSimilarMatches                    );
            Add(result, "decimals"            , PluginResources.InspectorDecimals                          );
            Add(result, "history"             , PluginResources.InspectorHistory                           );
            Add(result, "thresholds"          , PluginResources.InspectorThresholds                        );
            Add(result, "warning"             , PluginResources.InspectorWarning                           );
            Add(result, "critical"            , PluginResources.InspectorCritical                          );
            Add(result, "invert"              , PluginResources.InspectorInvertThresholds                  );
            Add(result, "graphRange"          , PluginResources.InspectorGraphRange                        );
            Add(result, "minimum"             , PluginResources.InspectorMinimum                           );
            Add(result, "maximum"             , PluginResources.InspectorMaximum                           );
            Add(result, "colors"              , PluginResources.InspectorColors                            );
            Add(result, "text"                , PluginResources.InspectorText                              );
            Add(result, "accent"              , PluginResources.InspectorAccent                            );
            Add(result, "background"          , PluginResources.InspectorBackground                        );
            Add(result, "noSensors"           , PluginResources.InspectorNoSensors                         );
            Add(result, "tokenHint"           , PluginResources.InspectorTokenHint                         );
            Add(result, "profile"             , PluginResources.InspectorProfile                           );

            // Keep these keys in sync with data-i18n-title attributes in property-inspector.html.
            Add(result, "profileTip"          , PluginResources.InspectorProfileToolTip                    );
            Add(result, "sensorSearchTip"     , PluginResources.InspectorSensorSearchToolTip               );
            Add(result, "sensorSelectionTip"  , PluginResources.InspectorSensorSelectionToolTip            );
            Add(result, "layoutTip"           , PluginResources.InspectorLayoutToolTip                     );
            Add(result, "showHardwareTip"     , PluginResources.InspectorShowHardwareToolTip               );
            Add(result, "showSensorTip"       , PluginResources.InspectorShowSensorToolTip                 );
            Add(result, "showUnitTip"         , PluginResources.InspectorShowUnitToolTip                   );
            Add(result, "showIconTip"         , PluginResources.InspectorShowIconToolTip                   );
            Add(result, "decimalsTip"         , PluginResources.InspectorDecimalsToolTip                   );
            Add(result, "historyTip"          , PluginResources.InspectorHistoryToolTip                    );
            Add(result, "warningThresholdTip" , PluginResources.InspectorWarningThresholdToolTip           );
            Add(result, "criticalThresholdTip", PluginResources.InspectorCriticalThresholdToolTip          );
            Add(result, "invertThresholdsTip" , PluginResources.InspectorInvertThresholdsToolTip           );
            Add(result, "graphMinimumTip"     , PluginResources.InspectorGraphMinimumToolTip               );
            Add(result, "graphMaximumTip"     , PluginResources.InspectorGraphMaximumToolTip               );
            Add(result, "textColorTip"        , PluginResources.InspectorTextColorToolTip                  );
            Add(result, "accentColorTip"      , PluginResources.InspectorAccentColorToolTip                );
            Add(result, "backgroundColorTip"  , PluginResources.InspectorBackgroundColorToolTip            );
            Add(result, "warningColorTip"     , PluginResources.InspectorWarningColorToolTip               );
            Add(result, "criticalColorTip"    , PluginResources.InspectorCriticalColorToolTip              );
            Add(result, "languageTip"         , PluginResources.InspectorLanguageToolTip                   );
            Add(result, "useTLSTip"           , PluginResources.InspectorUseTLSToolTip                     );

            Add(result, "connection"          , LanguageResources.ConnectionHeader);
            Add(result, "appearance"          , LanguageResources.SettingsAppearanceCategoryHeader         );
            Add(result, "language"            , LanguageResources.LanguageHeader                           );
            Add(result, "save"                , LanguageResources.SettingsSaveHeader                       );
            Add(result, "addConnection"       , LanguageResources.AddConnectionTitle                       );
            Add(result, "editConnection"      , LanguageResources.EditConnectionTitle                      );
            Add(result, "delete"              , LanguageResources.RemoveCredentialHeader                   );
            Add(result, "name"                , LanguageResources.ConnectionNameHeader                     );
            Add(result, "host"                , LanguageResources.ConnectionHostHeader                     );
            Add(result, "port"                , LanguageResources.ConnectionPortHeader                     );
            Add(result, "useTLS"              , LanguageResources.ConnectionUseTLSHeader                   );
            Add(result, "allowUntrusted"      , LanguageResources.ConnectionAllowUntrustedCertificateHeader);
            Add(result, "token"               , LanguageResources.ConnectionAuthenticationTokenHeader      );
            Add(result, "connectionNameTip"   , LanguageResources.ConnectionNameToolTip                    );
            Add(result, "connectionHostTip"   , LanguageResources.ConnectionHostToolTip                    );
            Add(result, "connectionPortTip"   , LanguageResources.ConnectionPortToolTip                    );
            Add(result, "connectionTokenTip"  , LanguageResources.ConnectionAuthenticationTokenToolTip     );
            Add(result, "allowUntrustedTip"   , LanguageResources.ConnectionSecurityUntrustedWarning       );
            Add(result, "automatic"           , LanguageResources.AutoButton                               );
            Add(result, "none"                , LanguageResources.FanControlModeOff                        );
            Add(result, "cancel"              , LanguageResources.CancelHeader                             );

            return result;
        }

        #endregion

        #region Private

        /// <summary>
        /// Adds a non-null resource value to the translation map.
        /// </summary>
        /// <param name="result">The destination map.</param>
        /// <param name="key">The stable translation key.</param>
        /// <param name="value">The localized resource value.</param>
        private static void Add(IDictionary<string, string> result, string key, string value)
        {
            result[key] = value ?? key;
        }

        #endregion
    }
}
