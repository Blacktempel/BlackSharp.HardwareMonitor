// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.Theming;
using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Specifies configuration used by the hardware monitor component.
    /// </summary>
    public sealed class HardwareMonitorSettings
    {
        #region Fields

        /// <summary>
        /// Defines the default progress indicator delay.
        /// </summary>
        public static readonly TimeSpan DefaultProgressIndicatorDelay   = TimeSpan.FromSeconds(1);

        /// <summary>
        /// Defines the default service reconnect interval.
        /// </summary>
        public static readonly TimeSpan DefaultServiceReconnectInterval = TimeSpan.FromSeconds(10);

        /// <summary>
        /// Defines the default update interval.
        /// </summary>
        public static readonly TimeSpan DefaultUpdateInterval           = TimeSpan.FromSeconds(1);

        /// <summary>
        /// Defines the default duration of a live sensor history.
        /// </summary>
        public const int DefaultSensorHistoryDurationMinutes           = 15;

        /// <summary>
        /// Defines the maximum configurable duration of a live sensor history.
        /// </summary>
        public const int MaximumSensorHistoryDurationMinutes           = 60;

        /// <summary>
        /// Defines the expected size of default font size.
        /// </summary>
        public const double DefaultFontSize                            = 12;

        /// <summary>
        /// Defines the default inactive-tab update interval multiplier.
        /// </summary>
        public const double DefaultInactiveTabUpdateIntervalMultiplier = 5;

        /// <summary>
        /// Defines the fixed maximum inactive tab update interval multiplier value used by this component.
        /// </summary>
        public const double MaximumInactiveTabUpdateIntervalMultiplier = 100;

        /// <summary>
        /// Defines the default ping cycle interval.
        /// </summary>
        public const int    DefaultPingCycleInterval                   = 5;

        /// <summary>
        /// Defines the fixed maximum ping cycle interval value used by this component.
        /// </summary>
        public const int    MaximumPingCycleInterval                   = 1000;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the font size.
        /// </summary>
        public double FontSize { get; set; } = DefaultFontSize;

        /// <summary>
        /// Gets or sets how many minutes live sensor values are retained in memory.
        /// </summary>
        public int SensorHistoryDurationMinutes { get; set; } = DefaultSensorHistoryDurationMinutes;

        /// <summary>
        /// Gets or sets the font family.
        /// </summary>
        public string FontFamily { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the local category order used by every connection tab.
        /// </summary>
        public List<HardwareKind> HardwareDisplayOrder { get; set; } = new(HardwareKindDisplayOrder.Default);

        /// <summary>
        /// Gets or sets the progress indicator delay.
        /// </summary>
        [JsonIgnore]
        public TimeSpan ProgressIndicatorDelay { get; set; } = DefaultProgressIndicatorDelay;

        /// <summary>
        /// Gets or sets the service reconnect interval.
        /// </summary>
        [JsonIgnore]
        public TimeSpan ServiceReconnectInterval { get; set; } = DefaultServiceReconnectInterval;

        /// <summary>
        /// Gets or sets the connection profiles shown as live tabs.
        /// </summary>
        public List<HardwareMonitorConnectionProfile> ConnectionProfiles { get; set; } = new();

        /// <summary>
        /// Gets or sets a value indicating whether the one-time initial connection setup has been completed.
        /// </summary>
        public bool InitialSetupCompleted { get; set; }

        /// <summary>
        /// Gets or sets the UTC time at which the donation reminder was last displayed.
        /// </summary>
        public DateTimeOffset? DonationReminderLastShownUtc { get; set; }

        /// <summary>
        /// Gets or sets the earliest UTC time at which the donation reminder may be displayed again.
        /// </summary>
        public DateTimeOffset? DonationReminderNextDisplayUtc { get; set; }

        /// <summary>
        /// Gets or sets the selected connection profile identifier.
        /// </summary>
        public string SelectedConnectionProfileID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the language.
        /// </summary>
        public string Language { get; set; } = Culture.GetSystemDefaultName();

        /// <summary>
        /// Gets or sets whether the unprivileged service tray is available in this user's session.
        /// </summary>
        public bool EnableTrayIcon { get; set; } = true;

        /// <summary>
        /// Gets or sets whether the tray closes when its service announces a normal shutdown.
        /// </summary>
        public bool CloseTrayOnServiceShutdown { get; set; } = true;

        /// <summary>
        /// Gets or sets whether the tray starts when the current user signs in.
        /// </summary>
        public bool StartTrayAtLogin { get; set; }

        /// <summary>
        /// Gets or sets the theme mode.
        /// </summary>
        public ApplicationThemeMode ThemeMode { get; set; } = ApplicationThemeMode.System;

        /// <summary>
        /// Gets or sets whether seasonal interface decorations may be displayed.
        /// </summary>
        public bool SpecialEffectsEnabled { get; set; } = true;

        /// <summary>
        /// Gets or sets whether visible seasonal decorations animate.
        /// </summary>
        public bool AnimateSpecialEffects { get; set; } = true;

        /// <summary>
        /// Gets or sets the decorations eligible for automatic seasonal display.
        /// </summary>
        public List<SpecialEffectKind> EnabledSpecialEffects { get; set; } = new(SpecialEffectSchedule.Available);

        /// <summary>
        /// Gets or sets a decoration to display throughout the year, or automatic scheduling.
        /// </summary>
        public SpecialEffectKind ForcedSpecialEffect { get; set; } = SpecialEffectKind.Automatic;

        /// <summary>
        /// Gets or sets the temperature unit used to present sensor values.
        /// </summary>
        public TemperatureUnit TemperatureUnit { get; set; } = TemperatureUnit.Celsius;

        /// <summary>
        /// Gets or sets the client-side on-screen display preferences.
        /// </summary>
        public OnScreenDisplaySettings OnScreenDisplay { get; set; } = new();

        /// <summary>
        /// Gets or sets the sensors saved to the favorites view.
        /// </summary>
        public List<FavoriteSensorReference> FavoriteSensors { get; set; } = new();

        /// <summary>
        /// Gets or sets the inactive tab update interval multiplier.
        /// </summary>
        public double InactiveTabUpdateIntervalMultiplier { get; set; } = DefaultInactiveTabUpdateIntervalMultiplier;

        /// <summary>
        /// Gets or sets the ping cycle interval.
        /// </summary>
        public int PingCycleInterval { get; set; } = DefaultPingCycleInterval;

        #endregion
    }
}
